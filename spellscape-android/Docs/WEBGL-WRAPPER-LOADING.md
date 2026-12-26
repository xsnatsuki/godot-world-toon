# Loading bertahap untuk pembungkus WebGL Spellscape (route WebView)

Panduan ini untuk jalur **(a)** di `REVERSE.md`: membungkus build WebGL asli
(`Build/ra7.*.unityweb` + `game-index.html`) di dalam APK WebView. Gejalanya:
loading mentok lama di **99%** pada peluncuran pertama. Dokumen ini menjelaskan
(a) penyebabnya, (b) perubahan config untuk meringankan, dan (c) pola layar
loading bertahap dengan persen dari **sinyal nyata** — bukan animasi palsu.

> Catatan: proyek `spellscape-android/` di repo ini adalah rekreasi native hasil
> rombakan yang sama sudah diterapkan di dalamnya (`LoadingScreen.cs` +
> `SpellscapeBootstrap.BootSequence`). Di wrapper WebGL ada batas yang tidak
> bisa dilewati — dijelaskan apa adanya di bawah.

## 1. Kenapa mentok di 99%

- Progress bar bawaan Unity WebGL (`onProgress` pada `createUnityInstance`)
  hanya mencapai ~1.0 setelah **inisialisasi engine selesai**, termasuk
  kompilasi program shader yang dipakai saat frame pertama digambar.
- Build asli menghangatkan **±500 program shader** saat dimuat (`REVERSE.md`).
  Semua kompilasi itu terjadi dalam satu blok menjelang frame pertama —
  secara data unduhan sudah 100%, tetapi engine belum menggambar apa pun,
  sehingga bar terlihat membeku di 99%.
- Di HP diperberat oleh cap canvas bawaan `?res=1080` (halaman asli memakai
  `cap = parseInt(q.get("res") || "1080")`) × `devicePixelRatio` layar asli.

## 2. Ringankan beban per frame (ubah config loader di `game-index.html`)

Dua cara mencapai buffer 540p (pilih salah satu):

**Cara A — paling simpel (pakai fitur halaman asli).** Muat `index.html?res=540`
di WebView, jangan utak-atik fungsi `ratio()` bawaan. Buffer akan dibatasi
tinggi ≤540 di semua DPR. Kekurangan: `devicePixelRatio` tidak literal 1,
tetapi efektifnya sama (buffer kecil).

**Cara B — literal: DPR 1 + buffer tetap 960×540.**

```diff
  const config = {
    dataUrl: "Build/ra7.data.unityweb",
    frameworkUrl: "Build/ra7.framework.js",
    codeUrl: "Build/ra7.wasm.unityweb",
-   devicePixelRatio: ratio(),
+   devicePixelRatio: 1,
+   matchWebGLToCanvasSize: false,
-   // ... sisanya tetap
  };
```

```html
<!-- canvas: buffer 540p tetap, CSS memenuhi layar (upscale oleh browser) -->
<canvas id="unity-canvas" width="960" height="540"></canvas>
<style>
  #unity-canvas { position: fixed; inset: 0; width: 100%; height: 100%; display: block; }
</style>
```

Catatan aspek: 960×540 adalah 16:9. Bila layar bukan 16:9, CSS di atas akan
meregangkan gambar. Bila tidak mau distorsi, hitung ukuran CSS di JS agar
rasio terjaga (letterbox), atau pakai Cara A.

Lalu pertahankan yang sudah benar dari config asli:

- `antialias: false` — **sudah mati** di build asli, jangan dinyalakan (MSAA
  sangat mahal di GPU HP).
- `powerPreference: "high-performance"` — sudah benar.
- Ekstensi `KHR_parallel_shader_compile` pada konteks WebGL2 — sudah diminta
  halaman asli; artinya browser *boleh* mengompilasi program secara paralel/
  asinkron bila mendukung. Tidak ada sakelar tambahan yang bisa kita tambahkan
  dari wrapper — kompilasi tetap terjadi saat program pertama dipakai. Tuas
  utama dari sisi wrapper adalah **piksel lebih sedikit** (540p + DPR 1),
  yang menurunkan beban GPU per frame secara besar-besaran.

## 3. Layar loading bertahap dengan persen nyata

Prinsipnya sama seperti game lain: bar dibagi per tahap, dan persen di dalam
tahap **hanya bergerak saat sinyal nyata terjadi**. Selama tahap kompilasi,
bar berhenti di batas tahapnya sementara spinner + timer detik berjalan
menampilkan pekerjaan nyata sedang berlangsung. Tidak ada persen karangan.

| Tahap | Rentang | Sinyal nyata yang menggerakkannya |
|---|---|---|
| 1. Unduh data & kompilasi wasm | 0–70% | callback `onProgress` loader (proporsional terhadap data yang terunduh) |
| 2. Kompilasi shader & init engine | 70–92% | mulai saat `onProgress` mencapai 1 (data selesai) → instance selesai dibuat (88%) → frame pertama tergambar (92%) |
| 3. Masuk game | 92–100% | overlay disembunyikan setelah frame pertama terverifikasi |

Snippet siap tempel (gantikan progress bar bawaan di `game-index.html`).
Asumsinya ada elemen overlay `#loading-screen` berisi `#load-bar-fill`,
`#load-pct`, `#load-stage`, `#load-count`:

```js
let loaderPct = 0, shaderStart = 0, shaderTimer = null;
const elBar = document.getElementById('load-bar-fill');
const elPct = document.getElementById('load-pct');
const elStage = document.getElementById('load-stage');
const elCount = document.getElementById('load-count');

function setProgress(pct, label, count) {
  elBar.style.width = pct.toFixed(1) + '%';
  elPct.textContent = Math.round(pct) + '%';
  if (label) elStage.textContent = label;
  if (count !== undefined) elCount.textContent = count;
}

function onLoaderProgress(p) {
  // Tahap 1 (0-70%): mengikuti unduhan loader apa adanya.
  loaderPct = Math.max(loaderPct, p * 0.70);
  setProgress(loaderPct, 'Mengunduh data game (±140 MB)...', '');
  if (p >= 1 && !shaderStart) {
    // Tahap 2 dimulai: data selesai, engine sedang mengompilasi shader.
    // Persen TIDAK digerakkan palsu — timer hanya menampilkan detik nyata.
    shaderStart = performance.now();
    setProgress(70, 'Kompilasi shader & inisialisasi engine...', '0 detik');
    shaderTimer = setInterval(() => {
      const s = Math.round((performance.now() - shaderStart) / 1000);
      elCount.textContent = s + ' detik — peluncuran pertama paling lambat, jangan tutup aplikasi';
    }, 500);
  }
}

async function waitFirstFrames(canvas) {
  // Instance sudah ready + beberapa frame rAF berjalan = Unity menggambar.
  for (let i = 0; i < 8; i++) await new Promise(r => requestAnimationFrame(r));
  return canvas.width > 0;
}

createUnityInstance(canvas, config, onLoaderProgress)
  .then(async (unityInstance) => {
    setProgress(88, 'Memeriksa frame pertama...', elCount.textContent);
    await waitFirstFrames(canvas);
    if (shaderTimer) clearInterval(shaderTimer);
    setProgress(100, 'Siap!', '');
    document.getElementById('loading-screen').style.display = 'none';
    canvas.style.visibility = 'visible';
  })
  .catch((err) => {
    if (shaderTimer) clearInterval(shaderTimer);
    setProgress(loaderPct, 'Gagal memuat — periksa koneksi lalu muat ulang.', '');
    console.error(err);
  });
```

Watchdog (disarankan): bila tahap 2 melebihi ±180 detik, tampilkan tombol
"Tetap menunggu" / "Muat ulang" pada overlay — itu jauh lebih jujur daripada
mengarang persen baru.

### Kenapa tidak bisa menampilkan "Shader 214 / 500"?

Jumlah program shader dan progres kompilasinya **tidak terekspos** ke lapisan
wrapper — informasi itu hidup di dalam `.wasm` build asli. Menampilkan angka
pengandaian = persen palsu, persis yang kita hindari. Satu-satunya cara
menampilkan hitungan per-program adalah warmup bertahap **di dalam kode game
itu sendiri**, misalnya contoh untuk proyek aslinya bila source-nya tersedia:

```csharp
// Di loading screen game (proyek asal): panaskan ShaderVariantCollection
// per chunk antar-frame, laporkan warmed/total ke UI.
int done = 0;
foreach (var svc in variantCollections)
{
    svc.Warmup();                 // satu chunk per frame
    done++;
    loadingUi.SetText($"Shader {done} / {variantCollections.Count}");
    yield return null;
}
```

Di rekreasi native pada repo ini, pola persis itu sudah diterapkan:
`LoadingScreen` membagi bar data → shader → dunia, tahap shader me-render
setiap material sekali secara off-screen per frame dengan counter
`terpanaskan / total` yang nyata (`SpellscapeBootstrap.WarmupShadersRoutine`).

## 4. Catatan WebView (Android)

- Aktifkan JavaScript + DOM storage; **jangan** matikan hardware acceleration
  (`setLayerType(LAYER_TYPE_HARDWARE, ...)` adalah default yang benar) —
  WebGL butuh akselerasi GPU.
- Pakai cache default (`LOAD_DEFAULT`): chunk `.unityweb` dan hasil kompilasi
  wasm akan ter-cache browser, sehingga peluncuran berikutnya jauh lebih
  cepat. Konsekuensinya, ganti build harus disertai query versi baru agar
  cache lama tidak terpakai.
- Sajikan file build dari assets APK (mis. `WebViewAssetLoader`) atau server
  lokal; hindari `loadDataWithBaseURL` untuk build seukuran ini.
- Debug: `setWebContentsDebuggingEnabled(true)` pada build debug →
  buka `chrome://inspect` di desktop untuk melihat console dan memastikan
  tahap mana yang lambat.

## 5. Ekspektasi realistis

- Jumlah program shader (±500) **tidak berubah** — kompilasi tahap 2 tetap
  ada pada peluncuran pertama. Yang berubah: tidak ada lagi bar membingungkan
  yang membeku di 99% tanpa penjelasan, dan beban GPU per frame turun besar
  (540p, DPR 1, AA mati).
- Peluncuran kedua dan seterusnya terbantu cache HTTP + cache kompilasi
  browser/WebView.
- Menghapus tahap kompilasi sepenuhnya hanya mungkin dengan mengubah build
  aslinya (strip varian shader berlebih + warmup bertahap di loading
  screen-nya sendiri) — di luar jangkauan wrapper.

## Checklist penerapan

1. Pilih Cara A (`?res=540`) atau Cara B (DPR 1 + buffer 960×540).
2. Pastikan `antialias: false` tetap, `powerPreference` tetap.
3. Ganti progress bar bawaan dengan snippet bertahap di atas.
4. Tambahkan watchdog ±180 detik pada tahap kompilasi.
5. WebView: JS + DOM storage aktif, hardware acceleration aktif, cache default.
6. Uji peluncuran pertama (dingin) dan kedua (cache hangat) di HP target.
