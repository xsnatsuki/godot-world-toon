using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// SpellscapeAndroidBuild -------------------------------------------------------
// Editor helpers: apply the Android player settings and build a development
// APK with one click (menu: Spellscape > Build Android APK).
// Requirements on the build machine: Android SDK + JDK configured under
// Edit > Preferences > External Tools. Output lands in Builds/Spellscape.apk
// at the project root. For a Play Store build, switch Development off in
// BuildPlayerOptions below and build an AAB with buildAppBundle = true.
public static class SpellscapeAndroidBuild
{
    private const string ScenePath = "Assets/Scenes/Spellscape.unity";
    private const string BundleId = "com.xsnatsuki.spellscape";

    private static void ApplyAndroidSettings()
    {
        PlayerSettings.productName = "Spellscape";
        PlayerSettings.bundleVersion = "0.1.0";
        PlayerSettings.companyName = "xsnatsuki";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, BundleId);
        PlayerSettings.Android.bundleVersionCode = 1;
        PlayerSettings.asyncShaderCompilation = true; // off-load shader program compilation where the platform allows
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
        EditorUserBuildSettings.buildAppBundle = false;
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    [MenuItem("Spellscape/Apply Android Settings")]
    private static void ApplySettingsMenu()
    {
        ApplyAndroidSettings();
        Debug.Log("[Spellscape] Android player settings applied (" + BundleId + ", IL2CPP, ARM64, min SDK 26).");
    }

    [MenuItem("Spellscape/Build Android APK (Debug)")]
    private static void BuildAndroidDebug()
    {
        ApplyAndroidSettings();

        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds"));
        Directory.CreateDirectory(outDir);
        string outPath = Path.Combine(outDir, "Spellscape.apk");

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.AcceptExternalModificationsToPlayer | BuildOptions.Development,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log("[Spellscape] APK built: " + outPath + " (" + report.summary.totalSize / (1024 * 1024) + " MB)");
            EditorUtility.DisplayDialog("Spellscape", "Android APK built successfully:\n" + outPath, "OK");
        }
        else
        {
            Debug.LogError("[Spellscape] Android build failed with " + report.summary.totalErrors + " error(s). See Console.");
            EditorUtility.DisplayDialog("Spellscape", "Android build FAILED (" + report.summary.totalErrors + " errors).\nSee the Console for details.", "OK");
        }
    }

    [MenuItem("Spellscape/Validate Project")]
    private static void ValidateProject()
    {
        string sceneFull = Path.Combine(Application.dataPath, "Scenes", "Spellscape.unity");
        bool sceneOk = File.Exists(sceneFull);
        int scriptCount = Directory.Exists(Path.Combine(Application.dataPath, "Scripts"))
            ? Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs").Length
            : 0;
        Debug.Log("[Spellscape] Scene present: " + sceneOk + " · Scripts in Assets/Scripts: " + scriptCount +
                  " · Product: " + PlayerSettings.productName + " " + PlayerSettings.bundleVersion);
        EditorUtility.DisplayDialog("Spellscape",
            "Scene present: " + sceneOk + "\nScripts: " + scriptCount +
            "\nProduct: " + PlayerSettings.productName + " " + PlayerSettings.bundleVersion +
            "\nBuild scenes: " + EditorBuildSettings.scenes.Length, "OK");
    }
}
