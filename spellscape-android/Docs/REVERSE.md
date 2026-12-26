# Spellscape — catatan reverse (REA)

Game milik Natsuki. Sumber: https://meshy.land/s/wwaetM → https://meshy.land/games/spellscape-pp4uxn2byqco
Deskripsi resmi: "Tear a skyline open, fly through the gap, then rebuild it with a keystroke in this five-world spell sandbox."

## Metode REA (morluto/rea, MIT) yang diterapkan
- Triage kontainer/artefak dulu sebelum pilih alat; baca artefak asli, jangan menebak.
- Inventaris + hash semua file sebelum menyimpulkan; klaim harus ada buktinya (ukuran, header, nama objek).
- Web bundle: mulai dari origin halaman, temukan origin aset dari URL absolut di bundle/halaman, inventaris endpoint/file, bedakan fakta teramati vs inferensi.
- JS recovery (Wakaru) tidak diperlukan: game bukan bundle JS aplikasi, melainkan Unity WebGL; logika ada di WASM IL2CPP.
- Tidak menjalankan skrip asing dari repo REA; metodologinya saja yang diadaptasi (skill Eva: ~/workspace/custom-skills/reverse-engineering/SKILL.md).
- Batas: hanya aset game milik Natsuki, untuk dibungkus jadi APK miliknya sendiri.

## Temuan artefak (teramati)
- Halaman game (iframe target): https://spellscape-pp4uxn2byqco.meshy.art/landing-assets/3d-games/spellscape-pp4uxn2byqco/v10/index.html?lang=en
- Teknologi: **Unity WebGL, Unity 6000.7.0b7** (string di data.unity3d: `UnityFS ... 5.x.x ... 6000.7.0b7`), IL2CPP (Il2CppData/Metadata/global-metadata.dat 8.229.096 byte), URP (Unity.RenderPipelines.Universal.*), Input System, TextMeshPro, Timeline, VFX Graph, Physics, Terrain.
- productName "Spellscape", productVersion "0.1.0" (config di index.html).
- File build (raw/, SHA256 di raw/SHA256SUMS.txt):
  - Build/ra7.loader.js 28.600 B
  - Build/ra7.framework.js 349.815 B
  - Build/ra7.data.unityweb + .1..5 (6 bagian gzip, total terkompresi 141.213.696 B) → terdekompresi **159.464.069 B**, persis `size` di index.html
  - Build/ra7.wasm.unityweb 15.573.562 B → terdekompresi **52.039.106 B**, persis `size` di index.html
  - TemplateData/gravity-v29.jpg 2.024.526 B (3840×2160, latar loading)
- Kontainer data: magic `UnityWebData1.0`, header 270 B, entri: data.unity3d 125.062.864 B, resources.resource 25.681.168 B, RuntimeInitializeOnLoads.json, ScriptingAssemblies.json, boot.config (gfx-threading-mode=4, hdr-display-enabled=0), global-metadata.dat, unity default resources.
- ~500 shader program dihangatkan saat loading (komentar di index.html); halaman sendiri menyarankan PC performa tinggi + GPU hardware acceleration. Ini sebabnya berat di HP.
- Resolusi internal asli: tinggi canvas dibatasi 1080 (parameter ?res=), devicePixelRatio menyesuaikan. Antialias false, powerPreference high-performance.
- Bahasa: en/ja/zh (F9), teks loading + tips kontrol ada di index.html.

## Mekanik & kontrol (dari tips resmi di index.html)
- WASD gerak, Space lepas landas/terbang, E turun/mendarat, Shift lari, C blink/teleport.
- 1–5 / F pilih spell, klik kiri cast, klik kanan batal, Q Frost Nova langsung keluar.
- Scroll / F1–F3 ganti 3 set skill, Tab spell wheel.
- R: Chi Blast es/api, juga rotasi dan invert (naik/turun tanah).
- T pilih dunia (lima dunia), U ganti karakter, tahan L pulihkan scene, H bantuan, Esc pengaturan, F9 bahasa.
- Kelas Assembly-CSharp (namespace SC, 109 kelas dari RuntimeInitializeOnLoads.json) mengonfirmasi isi: City* (kota bisa dihancurkan/dibelah: CityCleft, CityCut, CityBreak, Destructible), Boss* (BossFight, BossEncounter, WyrmFight, MetrasFight, HelionFight), Oneill* (dunia silinder O'Neill), Genesis* (GenesisTide/Waygate/Trials), GrassSea, StormWall, SpellWheel, HeroMotion/HeroVitals, RoamCamera, Sfx, PerfBench/PerfStats, GameSettings, Loc.
- Sandbox mantra: tidak ada skor/level linear yang teramati; fokus menghancurkan/membangun ulang dunia + boss encounter.

## Jalur rombak ulang
Dipilih (a) bungkus build Unity asli persis ke APK WebView + kontrol sentuh.
Alasan: satu-satunya jalur salinan 100% (kode WASM + data aset bit-per-bit sama, dibuktikan hash). Bangun ulang Godot tidak akan sama (109 kelas, ~500 shader, aset 125 MB) dan melanggar syarat sama 100% dulu.
Optimasi HP sesudah salinan persis (tanpa ubah isi/mekanik):
- ?res=720 (dari 1080) untuk resolusi internal, bisa diubah.
- Latar loading diturunkan 3840→1920.
- largeHeap, hardware acceleration, layar landscape fullscreen, keep-screen-on.
- Kontrol sentuh: analog floating kiri (muncul hanya saat ditekan, dorong penuh = lari), geser kanan = kamera, tombol cast/batal/lompat-terbang/mendarat/blink/Q, baris spell 1–5+F, menu bersih untuk set skill/wheel/R/dunia/karakter/pulihkan/bantuan/pengaturan.
Keterbatasan jujur: WASM 52 MB + data 159 MB tetap harus dimuat ke memori; HP RAM kecil/GPU lemah bisa tetap berat atau gagal muat, sama seperti di browser HP. Optimasi mengurangi beban piksel, bukan isi game.
