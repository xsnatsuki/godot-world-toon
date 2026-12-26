# 🌸 World Toon — Godot 4

World datar style toon ala Genshin Impact: padang rumput luas, jalan setapak
melengkung, bukit hijau, gunung biru-ungu bersalju, pohon toon dan sakura,
batu, semak, bunga warna-warni, awan putih yang bergerak pelan, langit biru
cerah, dan matahari dengan bayangan lembut. Seluruh world dibangun prosedural
dari kode (`scripts/world.gd`), jadi gampang diubah-ubah.

## Cara menjalankan

1. Pasang [Godot 4.x](https://godotengine.org/download) (proyek ini dibuat dan
   dites dengan Godot 4.8 stable, renderer GL Compatibility biar ringan).
2. Buka Godot → **Import** → pilih file `project.godot` di folder ini.
3. Tekan tombol **Play** (▶) di kanan atas, atau F5.
4. Layar launcher muncul → tekan tombol **Main**.

## Kontrol

| Tombol | Fungsi |
|---|---|
| W A S D / tombol panah | Jalan |
| Shift | Lari |
| Space | Lompat |
| Mouse | Putar kamera |
| Esc | Lepas mouse |
| Klik | Tangkap mouse lagi |
| Layar sentuh (Android) | Tombol arah + lompat di layar, geser untuk putar kamera |

## Struktur proyek

- `launcher.tscn` + `scripts/launcher.gd` — layar pembuka + sistem update.
- `scripts/update_config.gd` — **konfigurasi URL server update** (ubah di sini).
- `main.tscn` + `scripts/world.gd` — world-nya, dibangun prosedural.
- `scripts/player.gd` — pemain third-person.
- `shaders/toon.gdshader` — shader toon (pencahayaan bertingkat + rim light).
- `export_presets.cfg` — preset ekspor Android & Linux.

## Launcher APK sekali instal + update di dalam game

Idenya: APK cukup diinstal **sekali**. Setelah itu, update konten
(scene, script, aset) diunduh dari dalam game sebagai file `.pck`,
tanpa install ulang.

Cara kerjanya saat game dibuka:

1. Launcher memuat `user://update.pck` bila ada (hasil update sebelumnya).
2. Launcher mengecek file manifest JSON dari Google Drive
   (`MANIFEST_FILE_ID` di `scripts/update_config.gd`).
3. Bila versi di manifest lebih baru dari versi lokal, `.pck` baru diunduh
   dengan progress bar, hash SHA-256-nya diverifikasi bila manifest
   menyediakannya, lalu dimuat dengan `ProjectSettings.load_resource_pack()`.
4. Bila offline / server belum diatur / unduhan gagal, game tetap masuk
   memakai versi lokal yang ada. Tidak akan terkunci di launcher.

### Menyiapkan server update di Google Drive

File update dihosting di Google Drive, launcher mengunduhnya lewat
direct download link (`https://drive.google.com/uc?export=download&id=FILE_ID`).

1. Unggah dua file ke Google Drive:
   - `manifest.json` (contohnya ada di `manifest.contoh.json`)
   - `game.pck` (hasil ekspor PCK dari Godot)
2. Klik kanan kedua file di Drive → **Bagikan** → ubah akses menjadi
   **"Siapa saja yang memiliki link"**.
3. Salin FILE_ID dari link berbagi. Link Drive bentuknya
   `https://drive.google.com/file/d/FILE_ID_DI_SINI/view?usp=sharing` —
   bagian `FILE_ID_DI_SINI` itulah yang disalin.
4. Isi `manifest.json`:
   ```json
   {
     "version": "1.1.0",
     "pck_url": "https://drive.google.com/uc?export=download&id=FILE_ID_PCK",
     "size": 12345678,
     "sha256": "hash_sha256_file_pck_dalam_hex"
   }
   ```
   Hash bisa dihitung dengan `sha256sum game.pck`.
5. Tempel FILE_ID **manifest.json** ke konstanta `MANIFEST_FILE_ID`
   di `scripts/update_config.gd`, **sebelum** mengekspor APK pertama.
   URL `.pck` tidak perlu masuk config — launcher mengambilnya dari
   dalam manifest, jadi update berikutnya cukup mengubah manifest.

### Menerbitkan update berikutnya (tanpa install ulang APK)

1. Ubah/tambah konten game sesukamu.
2. Di Godot: **Project → Export → Android → Export PCK/ZIP…**
   (ekspor `.pck`-nya saja, bukan APK).
3. Unggah `.pck` baru ke Drive, set berbagi "siapa saja yang memiliki
   link", salin FILE_ID barunya.
4. Perbarui `manifest.json`: naikkan `version`, ganti id di `pck_url`,
   sesuaikan `size` dan `sha256`. Unggah ulang manifest ke Drive memakai
   **Kelola versi / Manage versions** supaya FILE_ID manifest tetap sama
   (kalau FILE_ID manifest berubah, config di APK lama tidak akan
   menemukannya dan perlu APK baru).
5. Pemain membuka game → update terunduh otomatis. Selesai. 🎉

### Jebakan Google Drive (penting)

- **Halaman konfirmasi virus-scan:** file besar (umumnya di atas
  ±100 MB) yang diunduh dari Drive bisa disambut halaman konfirmasi
  "tidak bisa memindai virus" alih-alih file-nya. File `.pck`
  kecil-menengah umumnya aman lewat `uc?export=download`. Launcher
  sudah memeriksa magic header `GDPC` pada hasil unduhan; bila yang
  datang halaman HTML, update dibatalkan dan game tetap masuk versi
  lokal — tidak rusak, hanya tidak ter-update. Jaga ukuran `.pck`
  tetap kecil (kompres aset, hindari tekstur raksasa).
- **Berbagi harus publik:** bila file belum "siapa saja yang memiliki
  link", Drive mengembalikan halaman login HTML. Launcher mendeteksinya
  dan jatuh ke versi lokal.
- **Redirect:** direct link Drive memakai redirect; launcher sudah
  mengizinkan sampai 8 redirect.
- **Kuota unduhan Drive:** file yang sangat populer bisa kena batas
  unduhan harian Drive. Untuk skala kecil/teman-teman sendiri aman;
  kalau pemain sudah banyak, pindah ke hosting file biasa lebih stabil.

### Batasan yang perlu diketahui (jujur-jujuran)

- Update lewat `.pck` hanya bisa mengganti **konten**: scene, script
  GDScript, aset, shader, teks, dsb.
- Perubahan pada **mesin Godot itu sendiri, plugin native (GDExtension),
  izin Android, ikon/nama aplikasi, atau versi SDK** tetap membutuhkan
  APK baru yang diinstal ulang.
- File `.pck` update harus diekspor dengan versi Godot yang sama dengan
  APK yang terinstal.
- Link Drive sudah HTTPS; hash SHA-256 di manifest menjaga file
  unduhan tidak tertukar/rusak.

## Ekspor APK Android

Prasyarat (sekali pasang di komputer untuk build):

1. **Export template Android** untuk versi Godot yang sama:
   di Godot, **Editor → Manage Export Templates → Download and Install**.
2. **OpenJDK 17** dan **Android SDK** (command-line tools + platform-tools +
   build-tools). Cara paling gampang: pasang Android Studio, lalu di Godot
   buka **Editor → Editor Settings → Export → Android** dan isi path
   `Android SDK Path` dan `Java SDK Path`.
3. **Keystore** untuk menandatangani APK:
   - Debug (buat tes sendiri): Godot bisa membuatkannya, atau
     `keytool -genkeypair -v -keystore debug.keystore -alias androiddebugkey -storepass android -keypass android -keyalg RSA -keysize 2048 -validity 10000`
   - Release: buat keystore sendiri dan **simpan baik-baik** — APK update
     (kalau suatu saat perlu) harus ditandatangani kunci yang sama.
   Isi path keystore di **Project → Export → Android → (bagian keystore)**
   atau di Editor Settings untuk debug keystore.

Lalu ekspor:

1. **Project → Export**, preset **Android** sudah disiapkan
   (`com.natsuki.worldtoon`, arm64-v8a + x86_64, izin Internet aktif
   untuk sistem update).
2. Klik **Export Project**, simpan sebagai `world-toon.apk`.
3. Kirim APK ke HP, instal sekali. Berikutnya update lewat dalam game.

Catatan: preset di `export_presets.cfg` sudah termasuk izin `INTERNET`
dan `ACCESS_NETWORK_STATE` yang dibutuhkan launcher update.

## Mengubah world

Semua ada di `scripts/world.gd`, misalnya:

- Jumlah pohon: cari `while placed < 70`.
- Warna rumput/langit: cari `_build_ground()` dan `_build_environment()`.
- Seed acak: `_rng.seed = 20261226` — ganti angkanya, susunan world berubah.
