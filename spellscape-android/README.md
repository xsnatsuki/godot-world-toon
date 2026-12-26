# Spellscape — Android (Unity 2022.3 LTS)

Rekreasi game **Spellscape** untuk Android: sandbox sihir di kota yang bisa
**dirobek** (CityCleft), diterbangi, lalu **dibangun ulang dengan satu tombol**.
Dibuat ulang dari nol di Unity dengan mekanik yang dicocokkan dari data build
asli (lihat `Docs/REVERSE.md`), dengan visual prosedural low-poly yang
digenerate saat runtime dan UI sentuh penuh — dioptimalkan untuk HP kelas
menengah (shader mobile bawaan Unity, tanpa URP/VFX Graph).

## Cara membuka & menjalankan

1. Install **Unity 2022.3.62f1** (LTS) lewat Unity Hub, termasuk modul
   **Android Build Support** (SDK/NDK/JDK) bila ingin build APK.
2. Unity Hub → **Add/open project** → pilih folder `spellscape-android/`.
3. Buka scene `Assets/Scenes/Spellscape.unity`, tekan **Play**.
   Semua isi game dibuat saat runtime oleh `SpellscapeBootstrap`
   (tidak perlu menata object apa pun di scene).

## Cara build APK

Menu editor: **Spellscape → Build Android APK (Debug)**
(memerlukan Android SDK + JDK terpasang di *Preferences → External Tools*).

- Output: `Builds/Spellscape.apk`
- Bundle ID: `com.xsnatsuki.spellscape`, versi `0.1.0` (versionCode 1)
- IL2CPP + ARM64, min SDK 26
- Untuk rilis: matikan *Development* di `SpellscapeAndroidBuild.cs`
  dan aktifkan `buildAppBundle` bila ingin format AAB.

Menu lain: **Spellscape → Apply Android Settings**, **Spellscape → Validate Project**, **Spellscape → Build Update Bundle** (paket update data).

## Kontrol

### Keyboard/mouse (desktop, sama seperti aslinya)
- `WASD` bergerak · `Shift` lari · `Space` terbang/naik · `E` turun/landas
- `C` blink (teleport) · `Q` Frost Nova (langsung)
- `1–5`, `F` pilih spell · klik kiri tahan = charge, lepas = tembak · klik kanan = batal
- `R` tap = Chi Blast es/api · `R` tahan = invert/putar tanah · `R` tap ganda = Frost Nova
- `Scroll` (+Ctrl) / `F1–F3` ganti skill set · `Tab` spell wheel
- `T` ganti dunia · `U` ganti karakter · `L` tahan = rebuild scene
- `H` help · `Esc` settings · `F9` bahasa (EN/JA/ZH)

### Sentuh (Android)
- **Joystick kiri melayang**: muncul di titik sentuh; dorong penuh = lari.
- **Geser di separuh kanan layar** = kamera.
- **CAST** tahan untuk charge, lepas untuk menembak · **CANCEL** batal.
- **FLY** tap = lepas landas, tahan = naik · **LAND** tahan = turun.
- **BLINK**, **FROST** (Q instan) · bar spell `1–5` + `F`, tombol **SET** = ganti set.
- Menu kanan atas: skill set, spell wheel, elemen Chi, invert tanah, **7 dunia**,
  karakter, restore (tahan), bahasa, kualitas grafis, help, settings, respawn.

## Isi game

- **7 dunia**: Seaside City, Ring World, Mars, Greyhaven, The Vale,
  Night Stones, Aureole — lengkap dengan landmark Waygate, Genesis Tide pool,
  3 Trial ring, dan StormWall.
- **3 skill set** × (Chi Blast, Shuriken, Crimson Eye, Excalibur, Bloom Arc,
  Scan Shot, Frost Nova). Set 2: Black Hole / Thunder / Lightcutter / Bloom Bow.
  Excalibur & Chi Blast api bisa **memotong gedung** (CityCleft); tahan `L`
  untuk membangunnya kembali.
- **3 boss**: Metras, Nineteen, Helion (scan dengan `F` untuk melihat HP).
- **3 karakter**: Mio, Rin, Sora (tombol `U`/menu).
- **3 bahasa UI**: English / 日本語 / 中文 (`F9`).
- Suara efek **disintesis dari kode** (`SoundFX`) — tidak ada file audio.

## Performa (target HP mid-range)

- Kualitas **Low / Medium / High** (menu Settings): mengatur target FPS,
  bayangan, tekstur, dan **tinggi render internal** (405p / **540p** / 720p —
  default Medium = 540p), antialias selalu mati, devicePixelRatio 1. Build
  aslinya berat di HP karena ~500 shader program dipanaskan saat loading;
  di sini hanya shader mobile bawaan, kompilasinya asinkron
  (`asyncShaderCompilation`) dan di-warmup bertahap di layar loading.
- **Layar loading bertahap** (seperti game lain): *Memuat data* →
  *Kompilasi shader (terhitung per material)* → *Menyiapkan dunia*
  (langit → terrain → landmark & boss → spawn), baru masuk game setelah
  100% — persen selalu dari pekerjaan nyata, tidak pernah palsu/stuck.
- **Launcher + update dalam game**: pertama kali dibuka game mengecek
  manifest versi di GitHub (`version.json` via raw.githubusercontent.com);
  bila ada versi baru, file update (GitHub Release asset) diunduh dengan
  progress nyata, diverifikasi SHA-256, disimpan lokal, lalu dipakai.
  Offline/gagal unduh → otomatis menjalankan versi lokal terakhir, tidak
  pernah terkunci. Pola sama dengan launcher Godot. Detail:
  `Docs/LAUNCHER-UPDATE.md`.
- Pool projectile/efek dipakai ulang (tanpa alokasi per tembakan),
  mesh rumput digabung jadi satu draw, material di-share.
- Deteksi RAM otomatis menurunkan skala default di perangkat < 3 GB.

## Struktur

```
Assets/
  Scenes/Spellscape.unity     scene utama (kamera, cahaya, bootstrap)
  Scripts/
    SpellscapeBootstrap.cs    perakit utama + routing input keyboard
    LoadingScreen.cs            layar loading bertahap (persen nyata per tahap)
    PlayerController.cs       karakter (HeroMotion/Vitals), gerak & terbang
    RoamCamera.cs             kamera orbit orang-ketiga
    WorldBuilder.cs           bangun dunia aktif + landmark + restore
    WorldBuilderWorlds.cs     builder per-tema (city/ring/mars/vale/…)
    Destructible.cs           gedung/segmen yang bisa hancur & dipulihkan
    BossEncounter.cs          Metras / Nineteen / Helion
    SpellSystem.cs            charge/cast, AoE, cleft, efek (pool)
    Projectile.cs             projectile pooling
    SpellscapeData.cs         data spell/dunia/karakter + lokalisasi en/ja/zh
    MobileUI.cs               HUD, skill bar, joystick, tombol aksi
    MobileUIPanels.cs         menu / help / settings / spell wheel
    ProceduralFactory.cs      material, tekstur kanvas, mesh prosedural
    SoundFX.cs                SFX sintetis (tanpa file audio)
  Editor/SpellscapeAndroidBuild.cs   menu build APK & validasi proyek
Docs/
  REVERSE.md                  catatan reverse-engineering build asli
  raw-SHA256SUMS.txt          checksum file build asli
  reference/                  screenshot listing resmi (referensi tampilan)
  WEBGL-LOADING-DIAGNOSIS.md  diagnosis loading 99% + perbaikan wrapper
  LAUNCHER-UPDATE.md          pola launcher + update dalam game
  wrapper/                    shell WebView lengkap (MainActivity.kt, index.html, sc-inflate.js)
```

## Catatan

Ini adalah **rekreasi dari nol** berbasis data referensi asli (mekanik &
konten dicocokkan 100% dari build aslinya); seluruh visual low-poly
digenerate secara prosedural dari kode, bukan menyalin aset asli.
Dibuat untuk pembelajaran. Belum terverifikasi compile di editor Unity
oleh sandbox pengembangan — disarankan membuka proyek di Unity
2022.3.62f1 lalu menjalankan **Spellscape → Validate Project** dan Play
sebagai verifikasi akhir sebelum build APK.
