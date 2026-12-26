# ⚡ World MegaKit — Godot 4 (v1.2.101)

World stylized dengan visual mengikuti referensi **Zenless Zone Zero**
dan kamera dekat ala **Genshin Impact**: desa medieval kecil (3 rumah
rakitan modular, pagar kayu, gerobak, cerobong berasap) di padang rumput
dengan pohon MegaKit, kolam turquoise, dan langit biru. Karakter
pemainnya **Leviathan** — gadis berseragam sekolah bertopi telinga
kucing, tanpa senjata jangkar di punggung (dihilangkan di v1.2.101).
Animasinya full body dari Universal Animation Library:
idle → walk → jog → sprint → jump, blend halus, tangan berayun
berlawanan kaki, langkah tersinkron kecepatan di world. Ada fisika
beneran: peti, tong, dan bola bisa didorong; kolam memperlambat;
sprint memakai stamina; apel/kristal dipungut dengan **E**.
Aset MegaKit CC0 dari Quaternius + Leviathan aset milik Natsuki —
daftar lengkap di `assets/CREDITS.md`. Kereta tidak dipakai.

## Referensi visual & parameter (v1.2.101)

Bukan tebakan — parameter diambil dari referensi nyata:

- **Kamera Genshin**: Default Camera Distance Genshin 4,5–6,0
  (Genshin Impact Wiki, halaman Settings); di sini jarak bawaan
  **5,4 m**, FOV **52°**, pivot setinggi dada (1,55 m), offset bahu
  kanan **0,55 m**, smoothing follow, spring-arm raycast anti tembus
  pohon/rumah, zoom scroll/cubit 2,6–7,5 m. Karakter ~1/3 tinggi layar.
- **Shader ZZZ**: toon lighting bertingkat lit/shallow/shadow bands,
  outline, dan rim light (analisis shader ZZZ: HJT_Shaders, profil
  Zenless Zone Zero). Di sini: `DIFFUSE_TOON` + `SPECULAR_TOON`,
  rim 0,55, outline inverted-hull nyaris hitam
  (`shaders/outline.gdshader`, lebar 0,012) di karakter + model.
- **Palet/UI ZZZ**: panel nyaris hitam, huruf lemon-kuning, aksen
  acid-lime, sudut tegas, bayangan keras tanpa blur (analisis desain
  UI ZZZ: designbycurio). HUD + loading screen memakai palet itu;
  rumput hijau lebih dalam, kontras 1,12, saturasi 1,05, fog kebiruan.
- Jujur soal batas: aset MegaKit lowpoly tidak akan jadi persis ZZZ —
  yang disamakan adalah shading, outline, rim, palet, kamera, dan UI.

![World MegaKit](screenshot.png)

![Loading screen](loading-screenshot.png)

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
| Shift | Sprint (memakai stamina) |
| Scroll / cubit layar | Zoom kamera |
| E | Pungut item di dekat pemain |
| Space | Lompat |
| Mouse | Putar kamera |
| Esc | Lepas mouse |
| Klik | Tangkap mouse lagi |
| Layar sentuh (Android) | Tombol arah + lompat di layar, geser untuk putar kamera |

## Struktur proyek

- `launcher.tscn` + `scripts/launcher.gd` — layar pembuka + sistem update.
- `scripts/update_config.gd` — **konfigurasi URL update GitHub** (ubah di sini).
- `update/manifest.json` — manifest versi update yang dibaca launcher dari GitHub.
- `main.tscn` + `scripts/world.gd` — world-nya, dibangun prosedural.
- `scripts/player.gd` — pemain third-person.
- `assets/megakit/` — model glTF Stylized Nature + Medieval Village MegaKit (Quaternius, CC0).
- `assets/leviathan/` — `leviathan.glb` ber-rig (mesh Leviathan + skeleton &
  animasi idle/walk/jog/run/jump Universal Animation Library).
- `shaders/outline.gdshader` — outline inverted-hull ala ZZZ.
- `assets/models/` — apel & tong Poly Haven CC0 (lihat `assets/CREDITS.md`).
- `export_presets.cfg` — preset ekspor Android & Linux.

## Launcher APK sekali instal + update di dalam game (via GitHub)

Idenya: APK cukup diinstal **sekali**. Setelah itu, update konten
(scene, script, aset) diunduh dari dalam game sebagai file `.pck`
dari GitHub, tanpa install ulang aplikasi.

Cara kerjanya saat game dibuka:

1. Launcher memuat `user://update.pck` bila ada (hasil update sebelumnya).
2. Launcher mengecek manifest versi dari GitHub:
   `https://raw.githubusercontent.com/xsnatsuki/godot-world-toon/main/update/manifest.json`
   (URL-nya diatur di `scripts/update_config.gd`).
3. Bila versi di manifest lebih baru dari versi lokal, `.pck` baru diunduh
   dari GitHub Release dengan progress bar, hash SHA-256 dan magic `GDPC`
   diverifikasi, lalu dimuat dengan `ProjectSettings.load_resource_pack()`.
4. Bila offline / unduhan gagal, game tetap masuk memakai versi lokal
   yang ada. Tidak akan terkunci di launcher.

Manifest yang sedang aktif ada di `update/manifest.json` di repo ini:

```json
{
  "version": "1.2.101",
  "pck_url": "https://github.com/xsnatsuki/godot-world-toon/releases/download/update-v1.2.101/game.pck",
  "size": 18176000,
  "sha256": "1e0232c7eb3f5d1dfa8b3b7855a8891f12636822507f1f97e474c9045c106d6d"
}
```

### Menerbitkan update berikutnya (tanpa install ulang APK)

1. Ubah/tambah konten game sesukamu.
2. Ekspor `.pck` baru saja (bukan APK):
   - Di Godot: **Project → Export → Android → Export PCK/ZIP…**, atau
   - Headless: `godot --headless --path . --export-pack "Android" game.pck`
3. Buat **GitHub Release** baru di repo ini dengan tag, misalnya
   `update-v1.2.1`, lalu unggah `game.pck` sebagai aset release.
4. Perbarui `update/manifest.json`: naikkan `version`, ganti `pck_url`
   ke URL aset release baru, sesuaikan `size` dan `sha256`
   (hitung dengan `sha256sum game.pck`), lalu commit/push ke `main`.
5. Pemain membuka game → update terunduh otomatis. Selesai. 🎉

### Batasan yang perlu diketahui (jujur-jujuran)

- Update lewat `.pck` hanya bisa mengganti **konten**: scene, script
  GDScript, aset, shader, teks, dsb.
- Perubahan pada **mesin Godot itu sendiri, plugin native (GDExtension),
  izin Android, ikon/nama aplikasi, atau versi SDK** tetap membutuhkan
  APK baru yang diinstal ulang.
- File `.pck` update harus diekspor dengan versi Godot yang sama dengan
  APK yang terinstal.
- Repo harus publik (atau manifest + release bisa diakses tanpa login)
  supaya launcher bisa mengunduhnya.
- Link GitHub sudah HTTPS; hash SHA-256 di manifest menjaga file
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

- Jumlah pohon/tanaman: cari `_scatter(` di `_build_vegetation()`.
- Warna rumput/langit: cari `_build_ground()` dan `_build_environment()`.
- Rumah desa: `_house()` merakit dinding/atap modular MegaKit.
- Seed acak: `_rng.seed = 20261226` — ganti angkanya, susunan world berubah.

## Skema versi

Versi ditulis tiga angka di belakang, contoh `1.2.100`. Setiap update
naik satu: `1.2.101`, `1.2.102`, … sampai `1.2.999`; update berikutnya
`1.3.0`, lalu `1.3.1`, `1.3.2`, dan seterusnya. Launcher membandingkan
versi secara numerik per komponen (bukan string), jadi skema ini aman.
