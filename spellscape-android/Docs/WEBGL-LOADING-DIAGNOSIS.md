# Diagnosis: wrapper WebGL stuck di 99% — penyebab dari data build asli

Investigasi dilakukan langsung pada data yang terunduh
(`Build/ra7.*`, `TemplateData/`, `game-index.html` 52.754 byte, metadata
IL2CPP). Kesimpulan besarnya: **halaman aslinya sudah punya sistem
pre-compile shader yang canggih — dan sistem itulah yang mati di wrapper-mu.**

## Cara sistem aslinya bekerja (bukti dari kode)

`game-index.html` memuat `scShaders` (baris ~190–289) yang:

1. Mengunduh **`TemplateData/programs.bin`** (gzip) berisi daftar ±500 program
   shader (sumber vertex+fragment + binding atribut) hasil ekstraksi dari build.
2. Mengompilasi program-program itu **di thread driver sendiri** lewat
   `KHR_parallel_shader_compile`: create → compile (async) → link, maksimal
   6–12 program in-flight, potongan kerja 8 ms per tick agar UI tidak macet.
3. **Menahan engine** lewat `preRun` + run-dependency `"scShaders"` — engine
   tidak start sebelum semua program siap; sesudahnya, hook pada
   `linkProgram` WebGL menyerahkan program jadi ke engine (“*the engine starts
   when all are ready and gets them for free*”).
4. File `.unityweb` diunduh per-potongan oleh `scFiles` sambil di-gunzip
   `DecompressionStream` dan wasm di-`WebAssembly.compileStreaming` di latar.
5. Peta progress bar halaman: unduhan 0–60% → engine 60–70% → pre-compile
   **60–88%** (`60 + 28 × made/total`) → warmup di dalam game **88–100%**
   (`scLoading(p) = 88 + 12p` dari `SCLoading.jslib`).

## Akar masalah utama (terkonfirmasi): `programs.bin` tidak ada di paket

Inventaris zip `spellscape-data-100.zip` (23 entri, diverifikasi ulang):
`TemplateData/` **hanya berisi `gravity-v29.jpg`**. `SHA256SUMS.txt` pun hanya
mendaftar file `Build/*` + jpg + `game-index.html`. File yang dicari baris 220:

```js
fetch('TemplateData/' + file, ...)   // file = 'programs.bin', lalu 'programs-<dunia>.bin'
```

tidak ada di paket ini (file-file itu hidup di deployment ter-host
`spellscape-pp4uxn2byqco.meshy.art`). Akibatnya di wrapper:

`fetch` 404 → retry 2× → `catch` → `open()` → **pre-compile mati total** →
engine mengompilasi ±500 program **sinkron di main thread** saat warmup pass
di dalam game → bar merayap di 88–100% (terasa “99% lama banget”). Daftar
per-dunia (`programs-<name>.bin`, diminta game via `SCShaders.jslib`) juga
tidak ada → setiap pindah dunia kompilasi terjadi di titik pakai.

**Perbaikan wajib #1:** ambil folder `TemplateData/` utuh dari build ter-host
yang sama dengan `game-index.html` (termasuk `programs.bin` dan semua
`programs-*.bin`), taruh di `assets/game/TemplateData/` (fallback) dan sebagai
entri `files[]` manifest update. Tanpa file ini, optimasi lain tidak menolong.

## Penyebab sekunder khas WebView (semua terpetakan ke kode)

| # | Gejala di kode | Dampak di WebView Android |
|---|---|---|
| 1 | `if (fail > 2 \|\| !window.DecompressionStream \|\| !window.WebGL2RenderingContext) … skip` | WebView < Chromium 114 tidak punya `DecompressionStream` → pre-compile dilewati total; `scFiles` juga kehilangan streaming gunzip-nya |
| 2 | `if (!gl \|\| !ext) open()` — tanpa `KHR_parallel_shader_compile` pre-compile dilewati | ANGLE/driver lama di sebagian Mali/Adreno tidak mengekspos ekstensi ini → kompilasi sinkron ala engine |
| 3 | Deteksi `SwiftShader\|llvmpipe\|WARP` → `S.hold=true`, menunggu tombol “Continue anyway” (`#nocard`) | GPU process WebView crash/fallback ke software → halaman menunggu tap yang mungkin tertutup splash native → tampak stuck permanen di tahap engine |
| 4 | Watchdog 45 dtk (utama) / 60 dtk (per-dunia) tanpa program baru siap → `open()` | Driver ter-throttle panas/di HPNow → watchdog menyerah lebih awal → sisa program dikompilasi engine secara sinkron |
| 5 | Crash-note `scPreparing` di localStorage: mati saat loading menaikkan `fail`; `fail>2` mematikan pre-compile | Android membunuh proses WebView karena tekanan memori (data 159 MB + pool program) itu biasa → setelah ±3 kematian, pre-compile mati permanen. Di origin `file://`, localStorage justru throw (tertangkap) sehingga hitungan tidak persisten — perilaku beda-beda per origin |
| 6 | `webglcontextlost` sebelum mulai → `location.reload()` | Di RAM kecil: pool ±500 program + heap wasm → GPU OOM → reload → mulai dari nol → loop yang terlihat seperti stuck |
| 7 | `cacheControl: () => "no-store"` + serving tanpa header cache | Loader Unity tidak memakai cache-nya sendiri; fetch `scFiles` pun tanpa `Cache-Control` dari `WebViewAssetLoader` → 141 MB dibaca+di-gunzip ulang tiap launch. Lebih lambat, tapi bukan penyebab menit-an |
| 8 | `ratio()` cap 1080: landscape phone → buffer 2400×1080 | Fill cost + memori framebuffer besar memperparah #6; tidak menambah jumlah program |

## Cara memverifikasi di HP dalam 1 menit

Buka `chrome://inspect` → console WebView, cari:

| Log | Artinya |
|---|---|
| `SCPERF shaders programs.bin N in X s` | Pre-compile **berjalan**; X detik adalah biaya sebenarnya di HP itu |
| `Shader preparation unavailable … 404` | **`programs.bin` tidak ditemukan server** — akar masalah #1 |
| `SCPERF parallel-compile=false` (dari patch wrapper) | Driver/WebView tidak mendukung `KHR_parallel_shader_compile` |
| `Shader preparation stands still at X of Y` | Watchdog menyerah (X/Y = progres nyata saat itu) |
| `Graphics reset while preparing: starting again` | Context lost → halaman reload (loop #6) |
| `localStorage.getItem('scStage')` → `shaders 214/500\|<kartu>\|<heap MB>` | Posisi persis kegagalan terakhir yang tercatat halaman |

## Perbaikan yang diterapkan di `Docs/wrapper/`

Kode lengkap shell + halaman ada di `Docs/wrapper/` (`MainActivity.kt`,
`index.html` = salinan halaman asli yang di-patch, `sc-inflate.js`).
Patch terhadap halaman asli (semua terdaftar eksplisit di file):

1. **Sajikan `TemplateData/` yang lengkap** (perbaikan #1 di atas) — handler
   `/game-v<versi>/` dan `/game-current/` di Kotlin melayaninya dari storage
   update atau fallback `assets/game/`.
2. **Origin https stabil** via `WebViewAssetLoader`
   (`appassets.androidplatform.net`) — localStorage, fetch, dan cache
   persisten; header `Cache-Control: immutable` hanya untuk URL berversi.
3. **Watchdog 45/60 dtk → 180 dtk** (driver HP yang panas tidak dipaksa menyerah).
4. **Ambang crash `fail>2` → `fail>6`** — tetap mencoba pre-compile dengan
   paralelisme kecil + mode hemat `scSafe`, bukan menyerah permanen.
5. **HP RAM < 4 GB: in-flight dibatasi 4** program (mengurangi lonjakan memori driver).
6. **Software renderer:** auto-`Continue` setelah 5 detik (tidak lagi menunggu tap tak terlihat).
7. **Batas resolusi default `?res=` 1080 → 540** + bar loader bergeser 10–60%
   karena 0–10% kini untuk tahap update launcher (`Docs/LAUNCHER-UPDATE.md`).
8. **Shim `DecompressionStream`** dengan inflater JS bawaan
   (`Docs/wrapper/sc-inflate.js` — DEFLATE streaming RFC 1951, header gzip
   di-strip di shim) untuk WebView < 114; hanya aktif bila implementasi
   native tidak ada. Terverifikasi byte-exact pada payload asli penuh
   (141 MB gzip → 159.464.069 byte, SHA-256 cocok). Shell sekaligus
   memeriksa versi WebView dan mencatatnya ke Logcat.
9. **Shell:** satu WebView hidup terus (jangan buat ulang), `LOAD_DEFAULT`
   (**jangan pernah `clearCache(true)`**), hardware acceleration selalu aktif,
   `android:configChanges` agar rotasi tidak menghancurkan WebView di tengah
   pre-compile, console halaman diteruskan ke Logcat (`SCPERF ...`).

## Cache shader: kenapa peluncuran berikutnya harusnya cepat

ANGLE menyimpan program terkompilasi di cache GPU profil WebView. Cache itu
hit hanya bila: **origin sama persis** tiap launch, **profil/direktori data
WebView sama** (jangan ganti `setDataDirectorySuffix`, jangan clear cache/data),
**atribut konteks sama**, dan GPU process tidak dibersihkan paksa. Peluncuran
pertama tetap membayar kompilasi ±500 program (itulah gunanya pre-compile
paralel di atas); peluncuran berikutnya seharusnya jatuh ke hitungan detik —
buktikan dengan dua baris `SCPERF shaders programs.bin ... in X s` berurutan
di Logcat. Membersihkan data aplikasi / ganti origin / update WebView besar
akan menghanguskan cache — wajar, dan hanya terjadi sekali.

## Batasan WebView Android yang relevan

- **Versi WebView terfragmentasi** (komponen Play Store, per OEM bisa tertinggal
  bertahun-tahun): `DecompressionStream` butuh Chromium ≥114;
  `KHR_parallel_shader_compile` bergantung versi ANGLE/driver;
  `WebViewAssetLoader` butuh androidx.webkit 1.6+. Shell mencatat versi + renderer.
- **GPU process bisa dibunuh LMK** kapan pun di bawah tekanan memori →
  `webglcontextlost` → halaman me-reload dirinya. Shell tidak boleh ikut
  me-reload/membuat WebView baru (loop ganda).
- **`webView.onPause()` menjeda timer** — jangan panggil saat loading; dan
  jangan andalkan halaman selesai pre-compile saat app di-background.
- **Termal**: kompilasi paralel 500 program memanaskan SoC; pada HP entry
  waktu bisa 2–3× lipat — watchdog 180 dtk di patch wrapper memberi ruang.
- **Tidak butuh COOP/COEP**: halaman tidak memakai `SharedArrayBuffer`
  (wasm compileStreaming biasa), jadi origin https biasa dari
  `WebViewAssetLoader` cukup; jangan tambahkan header isolasi yang tak perlu.

## Yang wrapper tidak bisa ubah (jujur)

Jumlah program (±500) ditentukan build asli; wrapper tidak bisa “memecah”
kompilasi internal engine lebih jauh dari yang sudah dilakukan halaman
aslinya (slice 8 ms + in-flight paralel + pool `linkProgram`). Mengurangi
jumlahnya hanya bisa lewat build ulang proyek asli (strip varian tak terpakai
di Graphics Settings / SVC ramping). Tugas wrapper adalah: **jangan sampai
sistem pre-compile itu mati** (file lengkap, origin benar, WebView modern,
watchdog longgar), **jangan sampai cache dibuang**, dan **tampilkan progres
jujurnya** (`made/total` sudah ada di halaman: `SCPERF` + `scStage`).

## Checklist pasang

1. Salin `TemplateData/` **utuh** dari build ter-host ke `assets/game/TemplateData/`.
2. Pasang `Docs/wrapper/index.html` + `sc-inflate.js` ke `assets/wrapper/`.
3. Pasang `MainActivity.kt` (+ dependency androidx.webkit 1.6.0+, appcompat),
   atribut manifest `configChanges` + `hardwareAccelerated` seperti di header file.
4. `files[]` manifest update menyertakan `Build/*` **dan** `TemplateData/*`.
5. Uji dingin vs hangat: `adb logcat | grep -E "SCPERF|Spellscape"` — bandingkan
   waktu `programs.bin` pada launch pertama dan kedua.
