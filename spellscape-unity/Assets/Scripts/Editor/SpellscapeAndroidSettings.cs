#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spellscape.Editor
{
    // Menu: Spellscape > Apply Android Settings
    // Mengatur PlayerSettings sesuai data build asli: productName, versi, IL2CPP, ARM64, orientasi.
    public static class SpellscapeAndroidSettings
    {
        [MenuItem("Spellscape/Apply Android Settings")]
        public static void Apply()
        {
            PlayerSettings.productName = "Spellscape";
            PlayerSettings.companyName = "Natsuki";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.natsuki.spellscape"); // ganti bila perlu

            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.gpuSkinning = true;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.High);

            Debug.Log("Spellscape: pengaturan Android diterapkan.");
        }
    }
}
#endif
