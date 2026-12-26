# Spellscape — Unity Android (versi 0.1.0)

Proyek Unity untuk Spellscape di Android. Targetnya: kontrol sentuh lengkap,
performa lancar di HP menengah, dan mekanik yang mengikuti build WebGL asli.

Status: **tahap kerangka**. Belum bisa dibandingkan 100% dengan build asli karena
source/asset Unity asli belum ada di repo ini (lihat bagian "Yang dibutuhkan").

## Spesifikasi

- Unity **6000.7.0b7**, render pipeline **URP**, **Input System**, **TextMeshPro**
  (bawaan uGUI 2.x), **Timeline**, **VFX Graph**, scripting **IL2CPP**, **ARM64**.
- `productName`: Spellscape, `bundleVersion`: 0.1.0.
- Deskripsi: *Tear a skyline open, fly through the gap, then rebuild it with a keystroke
  in this five-world spell sandbox.*
- Sandbox mantra, bukan game skor/level.

## Struktur

```
spellscape-unity/
  ProjectSettings/ProjectVersion.txt     # Unity 6000.7.0b7
  Packages/manifest.json                 # URP, Input System, uGUI/TMP, Timeline, VFX Graph
  Assets/Scripts/
    Input/VirtualControls.cs             # satu sumber input (keyboard + sentuh)
    Input/KeyboardInput.cs               # mapping keyboard & mouse
    Input/TouchControls.cs               # analog floating kiri + geser kanan kamera
    Gameplay/PlayerController.cs         # WASD, Shift lari, Space terbang, E turun, C blink
    Gameplay/SpellCaster.cs              # 1-5/F, 3 set skill, klik cast/batal, Q, R
    World/WorldManager.cs                # T dunia, U karakter, tahan L pulihkan, H, Esc, F9
    World/CityDestruction.cs             # kerangka CityCleft / CityCut / Destructible (stub)
    UI/MobileHUD.cs                      # tombol HP: cast/batal/terbang/mendarat/blink/Q, spell 1-5+F, menu
    Core/Localization.cs                 # en / ja / zh
    Core/MobileQuality.cs                # batas render scale, 60 FPS, tanpa sleep
    Editor/SpellscapeAndroidSettings.cs  # menu Spellscape > Apply Android Settings
```

## Kontrol

| Keyboard | Fungsi | Layar sentuh (HP) |
|---|---|---|
| WASD | Gerak | Analog floating kiri (muncul saat ditekan) |
| Shift | Lari | Dorong analog penuh |
| Space | Lepas landas / terbang | Tombol Fly |
| E | Turun / mendarat | Tombol Land |
| C | Blink / teleport | Tombol Blink |
| 1-5 / F | Pilih spell | Baris spell 1-5 + F |
| Klik kiri | Cast | Tombol Cast |
| Klik kanan | Batal | Tombol Cancel |
| Q | Frost Nova | Tombol Q |
| Scroll / F1-F3 | Ganti set skill | Menu → Skill Set |
| Tab | Spell wheel | Menu → Spell Wheel |
| R | Chi Blast es/api + rotasi/invert tanah | Tombol R |
| T | Pilih dunia | Menu → World |
| U | Ganti karakter | Menu → Character |
| Tahan L | Pulihkan scene | Tombol Restore (tahan) |
| H | Bantuan | Menu → Help |
| Esc | Pengaturan | Menu → Settings |
| F9 | Bahasa en/ja/zh | Menu → Language |
| — | Geser kanan | Kamera |

## Cara pakai

1. Buka folder `spellscape-unity` dengan Unity Hub (versi 6000.7.0b7, modul Android + IL2CPP).
2. Biarkan Package Manager mengunduh paket dari `Packages/manifest.json`.
3. Menu **Spellscape > Apply Android Settings** (sekali).
4. Buat scene utama, pasang `KeyboardInput`, `TouchControls`, `MobileQuality`,
   `WorldManager`, `SpellCaster`, `PlayerController`, dan `MobileHUD` (dengan `HoldButton`
   di setiap tombol). Canvas: Screen Space – Overlay, CanvasScaler mode *Scale With Screen Size*,
   reference 1920×1080.
5. Build Android: **File > Build Profiles > Android > Build** (APK/AAB).

## Optimasi HP

- Resolusi internal URP dibatasi (`mobileRenderScale` 0.75 di HP), target 60 FPS.
- Gunakan CharacterController (bukan Rigidbody) untuk pemain.
- Shader/efek: pakai URP Mobile/Simple Lit, batasi VFX Graph per spell, matikan shadow
  jarak jauh. Atur di URP Asset khusus Android.
- Input sentuh memakai EnhancedTouch (tanpa alokasi per frame).

## Yang belum / perlu dari kamu

- **Source Unity asli (Assets, Scenes, Prefabs, ProjectSettings)** atau ekspor yang bisa dibaca.
  Build WebGL (data 159 MB, WASM 52 MB) tidak bisa dipakai langsung sebagai proyek Unity.
  Kalau ingin, unggah file tertentu (misalnya daftar scene, nama dunia, nama spell, nilai
  cooldown/damage) dan saya sesuaikan kode.
- Nama dunia, nama spell, dan detail Chi Blast / rotasi tanah masih placeholder.
- Boss (Wyrm, Metras, Helion), dunia silinder O'Neill, Genesis Tide / Waygate / Trials,
  GrassSea, StormWall, HeroMotion/HeroVitals, RoamCamera, VFX, dan Timeline belum dibuat.
- CityCleft / CityCut / Destructible baru kerangka.
- Belum pernah dikompilasi: sandbox ini tidak punya Unity Editor. Pertama kali dibuka di
  Unity, kemungkinan perlu perbaikan kecil pada API.
- File `.meta` belum ada; Unity akan membuatnya otomatis saat pertama dibuka.
- Package name/bundle id (`com.natsuki.spellscape`) adalah dugaan, silakan ganti.
