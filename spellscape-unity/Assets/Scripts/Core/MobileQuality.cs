using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Spellscape.Core
{
    // Optimasi HP: batas resolusi internal, frame rate 60, orientasi landscape.
    public class MobileQuality : MonoBehaviour
    {
        [Range(0.5f, 1f)] public float mobileRenderScale = 0.75f;
        public int targetFps = 60;

        void Awake()
        {
            Application.targetFrameRate = targetFps;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            if (Application.isMobilePlatform)
            {
                var urp = UniversalRenderPipeline.asset;
                if (urp != null) urp.renderScale = mobileRenderScale;
            }
        }
    }
}
