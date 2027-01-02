package com.xsnatsuki.spellscapewrapper

import android.annotation.SuppressLint
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.util.Log
import android.webkit.ConsoleMessage
import android.webkit.JavascriptInterface
import android.webkit.WebChromeClient
import android.webkit.WebResourceRequest
import android.webkit.WebSettings
import android.webkit.WebView
import android.webkit.WebViewClient
import androidx.appcompat.app.AppCompatActivity
import androidx.webkit.WebViewAssetLoader
import org.json.JSONArray
import java.io.File
import java.io.FileInputStream
import java.io.InputStream
import java.net.URL
import java.security.MessageDigest
import java.util.concurrent.Executors

// Spellscape wrapper shell: a tiny WebView launcher (the game itself is
// downloaded in-game, see Docs/LAUNCHER-UPDATE.md). This file is the
// complete MainActivity — drop it into a fresh Android project with the
// dependency androidx.webkit:webkit:1.6.0+ and appcompat.
//
// APK asset layout expected by this shell:
//   assets/wrapper/index.html          (loader page, in Docs/wrapper/)
//   assets/wrapper/sc-inflate.js (DecompressionStream fallback)
//   assets/game/Build/...              (original WebGL build, fallback copy)
//   assets/game/TemplateData/...       (incl. programs.bin — REQUIRED, see
//                                       Docs/WEBGL-LOADING-DIAGNOSIS.md)
//
// AndroidManifest activity attributes that matter for long shader
// precompiles (rotation must NOT recreate the WebView mid-load):
//   android:configChanges="orientation|screenSize|keyboardHidden|smallestScreenSize"
//   android:hardwareAccelerated="true"   (never software rendering)
class MainActivity : AppCompatActivity() {
    private lateinit var webView: WebView
    private val mainHandler = Handler(Looper.getMainLooper())
    private val io = Executors.newSingleThreadExecutor()

    // One stable https origin for everything: localStorage, HTTP cache and
    // ANGLE's shader-program cache are all keyed by it across launches.
    private val assetLoader = WebViewAssetLoader.Builder()
        .setDomain("appassets.androidplatform.net")
        .addPathHandler("/wrapper/", WebViewAssetLoader.AssetsPathHandler(this))
        .addPathHandler("/game-current/", GameHandler(versioned = false))
        .addPathHandler("/game-v/", GameHandler(versioned = true))
        .build()

    // Serves game files: /game-v<version>/<path> from storage (immutable
    // cache headers — versioned URL), /game-current/<path> from the
    // "current" pointer dir with revalidation, both falling back to the
    // bundled copy in assets/game/.
    private inner class GameHandler(private val versioned: Boolean) : WebViewAssetLoader.PathHandler {
        override fun handle(path: String): WebViewAssetLoader.Response? {
            val rel = path.trimStart('/')
            if (versioned) {
                val sep = rel.indexOf('/')
                if (sep <= 0) return null
                val dir = File(filesDir, "update/v" + rel.substring(0, sep))
                return serve(rel.substring(sep + 1), listOf(dir), immutable = true)
            }
            val dirs = listOfNotNull(currentGameDir())
            return serve(rel, dirs, immutable = false)
        }
    }

    private fun serve(rel: String, dirs: List<File>, immutable: Boolean): WebViewAssetLoader.Response? {
        val cache = if (immutable) "public, max-age=31536000, immutable" else "public, max-age=0, must-revalidate"
        for (d in dirs) {
            val f = File(d, rel)
            if (f.isFile) {
                return WebViewAssetLoader.Response(
                    FileInputStream(f), mimeFor(rel), null, 200, "OK",
                    mapOf("Cache-Control" to cache)
                )
            }
        }
        val stream: InputStream = try {
            assets.open("game/$rel")
        } catch (e: Exception) {
            return null
        }
        return WebViewAssetLoader.Response(stream, mimeFor(rel), null, 200, "OK", mapOf("Cache-Control" to cache))
    }

    private fun currentGameDir(): File? {
        val ptr = File(filesDir, "update/current")
        if (!ptr.isFile) return null
        val v = runCatching { ptr.readText().trim() }.getOrDefault("")
        if (v.isEmpty()) return null
        val dir = File(filesDir, "update/v$v")
        return if (dir.isDirectory) dir else null
    }

    private fun mimeFor(path: String): String {
        val ext = path.substringAfterLast('.', "").lowercase()
        return when (ext) {
            "html" -> "text/html"
            "js" -> "text/javascript"
            "css" -> "text/css"
            "json" -> "application/json"
            "wasm" -> "application/wasm"
            "jpg", "jpeg" -> "image/jpeg"
            "png" -> "image/png"
            "webp" -> "image/webp"
            "txt" -> "text/plain"
            else -> "application/octet-stream" // .unityweb, .bin, .data...
        }
    }

    @SuppressLint("SetJavaScriptEnabled")
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        if (BuildConfig.DEBUG) WebView.setWebContentsDebuggingEnabled(true)
        checkWebViewVersion()

        webView = WebView(this)
        setContentView(webView)
        webView.settings.apply {
            javaScriptEnabled = true
            domStorageEnabled = true // page stores lang + crash notes + game version here
            // LOAD_DEFAULT on purpose: HTTP cache and ANGLE shader cache must
            // survive between launches. NEVER clearCache(true) in this shell.
            cacheMode = WebSettings.LOAD_DEFAULT
            mediaPlaybackRequiresUserGesture = false
        }
        // Surface the page's own timing lines (SCPERF ...) in Logcat so a
        // slow compile is diagnosable from `adb logcat | grep Spellscape`.
        webView.webChromeClient = object : WebChromeClient() {
            override fun onConsoleMessage(m: ConsoleMessage): Boolean {
                Log.d("SpellscapePage", "[${m.messageLevel()}] ${m.message()} @${m.sourceId()}:${m.lineNumber()}")
                return true
            }
        }
        webView.webViewClient = object : WebViewClient() {
            override fun shouldInterceptRequest(view: WebView?, req: WebResourceRequest?): WebViewAssetLoader.Response? =
                assetLoader.shouldInterceptRequest(req?.url)
        }
        webView.addJavascriptInterface(Bridge(), "AndroidBridge")
        webView.loadUrl("https://appassets.androidplatform.net/wrapper/index.html")
    }

    override fun onDestroy() {
        io.shutdownNow()
        webView.destroy()
        super.onDestroy()
    }

    // Android System WebView is updatable via the Play Store and versions
    // differ wildly per device. < 114 has no DecompressionStream (the page
    // ships an inflater-shim fallback) and an older ANGLE with slower shader compile.
    private fun checkWebViewVersion() {
        val pkg = runCatching { WebView.getCurrentWebViewPackage() }.getOrNull()
        val version = pkg?.versionName ?: "?"
        Log.i("Spellscape", "WebView $version (${pkg?.packageName})")
        val major = version.split('.').firstOrNull()?.toIntOrNull() ?: 0
        if (major in 1..113) {
            Log.w("Spellscape", "WebView < 114: no DecompressionStream, slower ANGLE. Update 'Android System WebView' from the Play Store if possible.")
        }
    }

    // JS -> native bridge. downloadUpdate is fire-and-forget: progress is
    // reported back through window.__scUpdateProgress(frac) and completion
    // through window.__scUpdateDone(ok), both on the main (JS) thread.
    private inner class Bridge {
        @JavascriptInterface
        fun downloadUpdate(filesJson: String, version: String) {
            io.execute {
                val ok = runCatching { downloadAndVerify(filesJson, version) }
                    .onFailure { Log.e("Spellscape", "update download failed", it) }
                    .getOrDefault(false)
                postJs("window.__scUpdateDone && window.__scUpdateDone($ok)")
            }
        }

        private fun downloadAndVerify(filesJson: String, version: String): Boolean {
            val arr = JSONArray(filesJson)
            val dir = File(filesDir, "update/v$version").apply { mkdirs() }
            var total = 0L
            for (i in 0 until arr.length()) total += arr.optJSONObject(i)?.optLong("size", 0L) ?: 0L
            if (total <= 0L) total = 1L
            var doneBytes = 0L
            for (i in 0 until arr.length()) {
                val f = arr.optJSONObject(i) ?: return false
                val path = f.optString("path")
                val url = f.optString("url")
                val sha = f.optString("sha256")
                if (path.isEmpty() || url.isEmpty()) return false
                val dest = File(dir, path)
                dest.parentFile?.mkdirs()
                val tmp = File(dest.parentFile, dest.name + ".tmp")
                val md = MessageDigest.getInstance("SHA-256")
                URL(url).openConnection().apply {
                    connectTimeout = 15000
                    readTimeout = 60000
                }.getInputStream().use { input ->
                    tmp.outputStream().use { out ->
                        val buf = ByteArray(64 * 1024)
                        var n: Int
                        while (input.read(buf).also { n = it } > 0) {
                            out.write(buf, 0, n)
                            md.update(buf, 0, n)
                            doneBytes += n
                            val frac = (doneBytes.toFloat() / total).coerceIn(0f, 1f)
                            postJs("window.__scUpdateProgress && window.__scUpdateProgress($frac)")
                        }
                    }
                }
                val hex = md.digest().joinToString("") { "%02x".format(it) }
                if (!hex.equals(sha, ignoreCase = true)) {
                    tmp.delete()
                    Log.e("Spellscape", "hash mismatch for $path")
                    return false
                }
                if (!tmp.renameTo(dest)) return false
            }
            // Every file verified: flip the "current" pointer atomically
            // (write temp + rename) so a crash mid-update keeps the old game.
            val ptrTmp = File(filesDir, "update/current.tmp")
            ptrTmp.parentFile?.mkdirs()
            ptrTmp.writeText(version)
            if (!ptrTmp.renameTo(File(filesDir, "update/current"))) return false
            Log.i("Spellscape", "update v$version installed and verified")
            return true
        }

        private fun postJs(stmt: String) {
            mainHandler.post { webView.evaluateJavascript(stmt, null) }
        }
    }
}
