using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Networking;

// GameUpdater ------------------------------------------------------------------
// Launcher-style update check, run as loading stage 0 before anything else.
// Same pattern as the Godot launcher: fetch a small version manifest from
// GitHub (raw.githubusercontent.com), download payload files attached to a
// GitHub Release, verify SHA-256 per file, store them under
// persistentDataPath/update/v<version>/, and only then boot the game.
// ANY failure (offline, timeout, HTTP error, corrupt manifest, hash
// mismatch) falls back to the last local version — the game never locks.
// Honest limit: IL2CPP code cannot hot-swap, so payloads are data bundles;
// code changes still ship as a new APK (see minLauncherVersion).
public class GameUpdater : MonoBehaviour
{
    // Live once this file is merged to main; until then the fetch 404s and
    // every boot simply falls back to the local version.
    public const string ManifestUrl =
        "https://raw.githubusercontent.com/xsnatsuki/godot-world-toon/main/spellscape-android/version.json";

    public static string CurrentVersion { get; private set; }
    public static string RemoteVersion { get; private set; }
    public static bool UsedOfflineFallback { get; private set; }
    public static bool NeedsNewerLauncher { get; private set; }
    public static bool UpdatedThisRun { get; private set; }
    public static AssetBundle ActiveBundle { get; private set; }

    private const string AppliedVersionKey = "spellscape_applied_version";

    [Serializable]
    private class ManifestFile
    {
        public string path;
        public string url;
        public string sha256;
        public long size;
    }

    [Serializable]
    private class UpdateManifest
    {
        public string version;
        public string minLauncherVersion;
        public string notes;
        public ManifestFile[] files;
    }

    private void Awake()
    {
        string applied = PlayerPrefs.GetString(AppliedVersionKey, "");
        CurrentVersion = string.IsNullOrEmpty(applied) ? Application.version : applied;
    }

    /// onProgress(frac 0..1 within the update stage, localizer key or null).
    /// Always finishes (never throws, never blocks forever) — failures just
    /// set UsedOfflineFallback and the caller boots the local version.
    public IEnumerator Run(Action<float, string> onProgress)
    {
        if (onProgress != null) onProgress(0f, "load_update_check");

        if (Application.internetReachability == NetworkReachability.NotReachable)
        {
            UsedOfflineFallback = true;
            if (onProgress != null) onProgress(1f, "load_update_offline");
            yield break;
        }

        var manifestReq = UnityWebRequest.Get(ManifestUrl);
        manifestReq.timeout = 6;
        yield return manifestReq.SendWebRequest();
        bool manifestOk = manifestReq.result == UnityWebRequest.Result.Success;
        string manifestText = manifestOk ? manifestReq.downloadHandler.text : null;
        manifestReq.Dispose();
        if (!manifestOk)
        {
            UsedOfflineFallback = true;
            if (onProgress != null) onProgress(1f, "load_update_offline");
            yield break;
        }

        UpdateManifest mf = null;
        try { mf = JsonUtility.FromJson<UpdateManifest>(manifestText); }
        catch (Exception) { mf = null; }
        if (mf == null || string.IsNullOrEmpty(mf.version) || mf.files == null || mf.files.Length == 0)
        {
            UsedOfflineFallback = true;
            if (onProgress != null) onProgress(1f, "load_update_offline");
            yield break;
        }
        RemoteVersion = mf.version;

        // Launcher too old for this payload: refuse the bundle, keep playing.
        if (!string.IsNullOrEmpty(mf.minLauncherVersion)
            && CompareVersions(Application.version, mf.minLauncherVersion) < 0)
        {
            NeedsNewerLauncher = true;
            if (onProgress != null) onProgress(1f, "load_update_needsapk");
            yield break;
        }

        if (CompareVersions(mf.version, CurrentVersion) <= 0)
        {
            // Already current (or local is newer): reuse a stored bundle.
            yield return LoadStoredBundle(mf.version);
            if (onProgress != null) onProgress(1f, "load_update_current");
            yield break;
        }

        if (onProgress != null) onProgress(0.05f, "load_update_downloading");

        string dir = Path.Combine(Application.persistentDataPath, "update", "v" + mf.version);
        long totalBytes = 0;
        for (int i = 0; i < mf.files.Length; i++) totalBytes += Mathf.Max(1L, mf.files[i].size);
        long doneBytes = 0;
        bool ok = true;

        for (int i = 0; i < mf.files.Length && ok; i++)
        {
            var f = mf.files[i];
            var req = UnityWebRequest.Get(f.url);
            req.timeout = 0; // payloads can be large: no timeout, progress is shown
            var op = req.SendWebRequest();
            while (!op.isDone)
            {
                if (onProgress != null)
                    onProgress(0.05f + 0.9f * (doneBytes + req.downloadProgress * f.size) / totalBytes, "load_update_downloading");
                yield return null;
            }
            bool reqOk = req.result == UnityWebRequest.Result.Success;
            byte[] data = reqOk ? req.downloadHandler.data : null;
            req.Dispose();
            if (!reqOk || data == null || !VerifySha256(data, f.sha256)) { ok = false; break; }

            string dest = Path.Combine(dir, f.path);
            string destDir = Path.GetDirectoryName(dest);
            if (!string.IsNullOrEmpty(destDir)) Directory.CreateDirectory(destDir);
            File.WriteAllBytes(dest, data);
            doneBytes += f.size;
        }

        if (!ok)
        {
            UsedOfflineFallback = true;
            if (onProgress != null) onProgress(1f, "load_update_offline");
            yield break;
        }

        PlayerPrefs.SetString(AppliedVersionKey, mf.version);
        PlayerPrefs.Save();
        CurrentVersion = mf.version;
        UpdatedThisRun = true;
        yield return LoadStoredBundle(mf.version);
        if (onProgress != null) onProgress(1f, "load_update_done");
    }

    private IEnumerator LoadStoredBundle(string version)
    {
        string dir = Path.Combine(Application.persistentDataPath, "update", "v" + version);
        if (!Directory.Exists(dir)) yield break;
        string[] bundles = Directory.GetFiles(dir, "*.bundle");
        if (bundles.Length == 0) yield break;
        var req = AssetBundle.LoadFromFileAsync(bundles[0]);
        yield return req;
        if (req.assetBundle != null)
        {
            if (ActiveBundle != null) ActiveBundle.Unload(false);
            ActiveBundle = req.assetBundle;
        }
    }

    private static bool VerifySha256(byte[] data, string expectedHex)
    {
        if (data == null || string.IsNullOrEmpty(expectedHex)) return false;
        string hex;
        using (var sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(data);
            hex = "";
            for (int i = 0; i < hash.Length; i++) hex += hash[i].ToString("x2");
        }
        return string.Equals(hex, expectedHex.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// Numeric dotted compare: "0.10.0" > "0.9.9". Missing parts are 0.
    public static int CompareVersions(string a, string b)
    {
        string[] pa = (a ?? "").Split('.');
        string[] pb = (b ?? "").Split('.');
        int n = Mathf.Max(pa.Length, pb.Length);
        for (int i = 0; i < n; i++)
        {
            int va = i < pa.Length ? ParsePart(pa[i]) : 0;
            int vb = i < pb.Length ? ParsePart(pb[i]) : 0;
            if (va != vb) return va < vb ? -1 : 1;
        }
        return 0;
    }

    private static int ParsePart(string s)
    {
        int v;
        return int.TryParse((s ?? "").Trim(), out v) ? v : 0;
    }
}
