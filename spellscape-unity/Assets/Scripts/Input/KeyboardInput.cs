using UnityEngine;
using UnityEngine.InputSystem;
using Spellscape.Core;

namespace Spellscape.Input
{
    // Mengisi VirtualControls dari keyboard + mouse (Input System baru).
    // Dijalankan sebelum gameplay agar layar sentuh & keyboard bisa dipakai bersamaan.
    [DefaultExecutionOrder(-100)]
    public class KeyboardInput : MonoBehaviour
    {
        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null) return;

            Vector2 mv = Vector2.zero;
            if (kb.wKey.isPressed) mv.y += 1;
            if (kb.sKey.isPressed) mv.y -= 1;
            if (kb.dKey.isPressed) mv.x += 1;
            if (kb.aKey.isPressed) mv.x -= 1;
            if (mv.sqrMagnitude > 1f) mv.Normalize();
            VirtualControls.Move = mv + VirtualControls.Move; // tambah ke analog sentuh
            VirtualControls.Move = Vector2.ClampMagnitude(VirtualControls.Move, 1f);

            VirtualControls.SprintHeld = kb.leftShiftKey.isPressed;
            VirtualControls.Sprint |= VirtualControls.SprintHeld;

            VirtualControls.FlyPressed |= kb.spaceKey.wasPressedThisFrame;
            VirtualControls.FlyHeld |= kb.spaceKey.isPressed;
            VirtualControls.DescendHeld |= kb.eKey.isPressed;
            VirtualControls.BlinkPressed |= kb.cKey.wasPressedThisFrame;
            VirtualControls.FrostNovaPressed |= kb.qKey.wasPressedThisFrame;
            VirtualControls.ChiBlastPressed |= kb.rKey.wasPressedThisFrame;
            VirtualControls.SpellWheelHeld |= kb.tabKey.isPressed;

            if (mouse != null)
            {
                VirtualControls.CastPressed |= mouse.leftButton.wasPressedThisFrame;
                VirtualControls.CancelPressed |= mouse.rightButton.wasPressedThisFrame;
                VirtualControls.SkillSetScroll += Mathf.Clamp(Mathf.RoundToInt(Mathf.Sign(mouse.scroll.ReadValue().y)), -1, 1);
            }

            Key[] spellKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.F };
            for (int i = 0; i < spellKeys.Length; i++)
                if (kb[spellKeys[i]].wasPressedThisFrame) VirtualControls.SpellPressed = i;

            Key[] setKeys = { Key.F1, Key.F2, Key.F3 };
            for (int i = 0; i < setKeys.Length; i++)
                if (kb[setKeys[i]].wasPressedThisFrame) VirtualControls.SkillSetPressed = i;
        }

        void LateUpdate()
        {
            VirtualControls.EndFrame();
        }
    }
}
