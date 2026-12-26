using UnityEngine;

namespace Spellscape.Input
{
    // Satu sumber input untuk keyboard (editor/PC) dan layar sentuh (Android).
    // Gameplay hanya membaca kelas ini; sumbernya diisi oleh TouchControls & HUD.
    public static class VirtualControls
    {
        public static Vector2 Move;        // -1..1, magnitudo = analog
        public static bool Sprint;         // dorong analog penuh = lari
        public static Vector2 LookDelta;   // geseran layar kanan per frame (piksel)

        public static bool FlyPressed;     // Space: lepas landas / terbang
        public static bool FlyHeld;        // Space ditahan: naik
        public static bool DescendHeld;    // E ditahan: turun
        public static bool BlinkPressed;   // C
        public static bool CastPressed;    // klik kiri / tombol cast
        public static bool CancelPressed;  // klik kanan / tombol batal
        public static bool FrostNovaPressed; // Q
        public static bool ChiBlastPressed;  // R
        public static bool SprintHeld;     // Shift (tombol)

        public static int SpellPressed = -1; // 0..4 = tombol 1-5, 5 = F
        public static int SkillSetPressed = -1; // 0..2 = F1-F3
        public static int SkillSetScroll;   // -1/0/+1 dari scroll
        public static bool SpellWheelHeld;  // Tab

        public static void EndFrame()
        {
            LookDelta = Vector2.zero;
            FlyPressed = FlyHeld = DescendHeld = false;
            BlinkPressed = CastPressed = CancelPressed = FrostNovaPressed = false;
            ChiBlastPressed = false;
            SpellPressed = -1;
            SkillSetPressed = -1;
            SkillSetScroll = 0;
        }
    }
}
