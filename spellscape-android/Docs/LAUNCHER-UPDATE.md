# Launcher kecil + update dalam game (pola manifest GitHub)

APK yang diinstal cukup sekali. Saat dibuka, launcher-nya mengecek versi
terbaru, mengunduh update di dalam game dengan progress bar yang jelas,
memverifikasi hash, lalu menjalankan versi terbaru. Bila offline atau unduhan
gagal, **versi lokal terakhir tetap dijalankan — game tidak pernah terkunci**.
Polanya sama dengan launcher game Godot yang sudah jalan: manifest versi di
`raw.githubusercontent.com` + file update sebagai GitHub Release asset.

## Cara kerja (alur)

1. **Boot (tahap 0 layar loading):** ambil manifest
   `version.json` dari GitHub (timeout 6 detik; offline langsung dilewati).
2. **Bandingkan versi** (numerik bertingkat, `0.10.0 > 0.9.9`) dan periksa
   `minLauncherVersion`. Launcher terlalu tua → bundle ditolak, game tetap jalan.
3. **Unduh payload** (satu file per entri `files[]`, dari GitHub Release asset)
   dengan progress **nyata** (byte terunduh / total byte semua file).
4. **Verifikasi SHA-256 per file.** Hash kosong/salah = file ditolak.
5. **Simpan utuh** ke `persistentDataPath/update/v<versi>/` (folder versi lama
   tidak disentuh sampai semua file lolos), catat versi terpasang, muat bundle.
6. **Lanjut boot game.** Toast memberi tahu hasil: *Diperbarui ke vX!* /
   *Offline — memainkan versi lokal* / *update tersedia — perbarui aplikasi*.
7. **Gagal apa pun** (offline, timeout, HTTP error, manifest rusak/404, hash
   mismatch, storage penuh): versi lokal terakhir dijalankan. Tidak pernah
   ada layar yang mengunci pemain.

Di proyek ini alurnya diimplementasikan di `Assets/Scripts/GameUpdater.cs`
dan dipanggil sebagai tahap pertama `SpellscapeBootstrap.BootSequence`
(stage 0 pada `LoadingScreen`: 0–10%).

## Manifest (`spellscape-android/version.json`)

```json
{
  "version": "0.2.0",
  "minLauncherVersion": "0.1.0",
  "notes": "Catatan rilis singkat.",
  "files": [
    {
      "path": "spellscape-update.bundle",
      "url": "https://github.com/xsnatsuki/godot-world-toon/releases/download/spellscape-android-v0.2.0/spellscape-update.bundle",
      "sha256": "<sha256 hex dari file>",
      "size": 123456
    }
  ]
}
```

- `version` — versi payload yang ditawarkan (format `X.Y.Z`).
- `minLauncherVersion` — pagar: payload hanya diterapkan bila versi aplikasi
  terpasang ≥ nilai ini. Perubahan **kode** tetap butuh APK launcher baru;
  manifest mengetahuinya dan meminta pengguna memperbarui aplikasi.
- `files[]` — satu entri per file: `path` relatif di folder versi,
  `url` = Release asset, `sha256` wajib, `size` untuk progress berbobot byte.

## Menerbitkan update — target Unity native (repo ini)

1. Naikkan `PlayerSettings.bundleVersion` (mis. `0.2.0`).
2. Menu **Spellscape → Build Update Bundle**: membuat
   `Builds/spellscape-update.bundle` dari `StreamingAssets/UpdateContent/`
   dan mencetak **sha256 + size** ke Console.
3. Buat **GitHub Release** dengan tag `spellscape-android-v0.2.0`, lampirkan
   file bundle-nya.
4. Isi `version.json` (version, url asset, sha256, size), commit ke `main`.
   CDN `raw.githubusercontent.com` biasanya memperbarui dalam ±5 menit.

Yang jujur soal batas Unity: kode IL2CPP tidak bisa hot-swap, jadi payload
adalah **AssetBundle data**. Isi bundle saat ini adalah
`StreamingAssets/UpdateContent/gameversion.txt` (bukti alur end-to-end:
terunduh, terverifikasi, termuat sebagai `GameUpdater.ActiveBundle`).
Konten nyata (tekstur/data JSON dari bundle) tinggal ditambahkan ke bundle
yang sama dan dibaca lewat `ActiveBundle`. Perubahan kode/logika tetap
dirilis sebagai APK baru — di situlah peran `minLauncherVersion`.

## Menerbitkan update — target pembungkus WebGL (route WebView)

Di sinilah pola “APK launcher kecil” berlaku penuh, karena game-nya adalah
file web: APK shell hanya berisi kode WebView + loader page (ukuran kecil),
seluruh game (build WebGL asli) diunduh saat pertama jalan.

1. **Shell memuat loader page lokal** (dari assets APK). Loader JS dari
   `Docs/WEBGL-WRAPPER-LOADING.md` didahului cek manifest yang sama
   (`fetch` ke `raw.githubusercontent.com/.../version.json`, timeout wajar).
2. **Bandingkan versi** dengan `localStorage`. Bila manifest lebih baru,
   unduh **semua entri `files[]`** (file `Build/*` + `index.html`, masing-masing
   dengan `sha256`/`size`) melalui **native bridge** (progress per byte
   diteruskan ke JS: `AndroidBridge` → callback `window.__onUpdateProgress`).
3. **Verifikasi per file di native** (Kotlin `MessageDigest` SHA-256),
   tulis ke `update/v<versi>/` lewat file `.tmp` lalu rename; setelah semua
   lolos, ganti file pointer `update/current` (temp + rename, crash-safe).
4. **Sajikan folder versi aktif** lewat `WebViewAssetLoader` ke loader page
   (`https://appassets.androidplatform.net/...`), lalu muat game dari sana.
   Progress bar loading game (`WEBGL-WRAPPER-LOADING.md`) tetap dipakai untuk
   tahap kompilasi shader sesudahnya.
5. **Fallback berlapis:** manifest tak terjangkau / unduhan gagal → folder
   `current` terakhir; belum ada sama sekali → **salinan asli bawaan di assets
   APK**, jadi instalasi pertama pun selalu bisa dibuka offline.

Contoh native bridge (Kotlin, ringkas — tempel ke proyek shell):

```kotlin
class NativeDownloader(private val ctx: Context) {
    // Dipanggil dari JS: AndroidBridge.downloadUpdate(filesJson, version)
    // Progress dilaporkan balik ke window.__onUpdateProgress(frac).
    fun downloadAndVerify(files: List<Entry>, version: String,
                          onProgress: (Float) -> Unit): Boolean {
        val dir = File(ctx.filesDir, "update/v$version").apply { mkdirs() }
        var doneBytes = 0L
        val total = files.sumOf { it.size }
        for (f in files) {
            val dest = File(dir, f.path)
            dest.parentFile?.mkdirs()
            val tmp = File(dest.parentFile, dest.name + ".tmp")
            val md = MessageDigest.getInstance("SHA-256")
            URL(f.url).openConnection().getInputStream().use { input ->
                tmp.outputStream().use { out ->
                    val buf = ByteArray(64 * 1024); var n: Int
                    while (input.read(buf).also { n = it } > 0) {
                        out.write(buf, 0, n); md.update(buf, 0, n)
                        doneBytes += n
                        onProgress((doneBytes.toFloat() / total).coerceIn(0f, 1f))
                    }
                }
            }
            val hex = md.digest().joinToString("") { "%02x".format(it) }
            if (!hex.equals(f.sha256, ignoreCase = true)) { tmp.delete(); return false }
            tmp.renameTo(dest)
        }
        // Semua lolos -> ganti pointer current secara atomik.
        val ptrTmp = File(ctx.filesDir, "update/current.tmp")
        ptrTmp.writeText(version)
        ptrTmp.renameTo(File(ctx.filesDir, "update/current"))
        return true
    }
}
```

Sisi JS loader cukup memanggil bridge itu saat manifest lebih baru dan
memetakan callback-nya ke tahap 0–10% layar loading; bila bridge mengembalikan
`false`, loader langsung memuat versi lokal/current — tidak ada jalan buntu.

## Tabel kegagalan

| Situasi | Hasil |
|---|---|
| Offline saat cek manifest | Versi lokal terakhir dijalankan (Unity: build terpasang; WebGL: folder `current`) |
| Unduhan putus di tengah | File `.tmp` dibuang; versi lama utuh, tetap dijalankan |
| Hash tidak cocok | File ditolak; fallback lokal |
| Manifest rusak / 404 | Fallback lokal |
| Launcher terlalu tua untuk payload | Bundle ditolak; toast meminta perbarui aplikasi |
| Storage penuh saat menulis | Exception ditangkap; fallback lokal |

## Paritas dengan launcher Godot

Manifest kecil di `raw.githubusercontent.com` + payload sebagai GitHub
Release asset + verifikasi SHA-256 + fallback versi lokal — identik polanya.
Yang disesuaikan per engine hanyalah lapisan unduh/sajinya:
`persistentDataPath` + AssetBundle di Unity, storage privat + bridge native +
`WebViewAssetLoader` di WebGL.

## Implementasi wrapper lengkap

Shell WebView siap pakai ada di `Docs/wrapper/` (`MainActivity.kt`,
`index.html`, `sc-inflate.js`), dan diagnosis akar masalah stuck 99%
— termasuk kenapa `TemplateData/programs.bin` yang hilang mematikan seluruh
pre-compile shader — ada di `Docs/WEBGL-LOADING-DIAGNOSIS.md`.
