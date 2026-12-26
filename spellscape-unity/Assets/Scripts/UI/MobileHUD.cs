using UnityEngine;
using UnityEngine.EventSystems;
using Spellscape.Input;
using Spellscape.World;

namespace Spellscape.UI
{
    // Tombol HUD mobile. Tombol tahan (hold) mengisi VirtualControls selama ditekan.
    // Setiap tombol di-wire di Inspector atau lewat HUD builder (lihat README).
    public class MobileHUD : MonoBehaviour
    {
        public enum Action { Cast, Cancel, Fly, Land, Blink, FrostNova, ChiBlast, Restore, Spell1, Spell2, Spell3, Spell4, Spell5, SpellF, SkillSet1, SkillSet2, SkillSet3, SpellWheel, World, Character, Help, Settings, Language }

        // Dipakai tombol: aksi sekali-tekan dikirim sebagai flag satu frame.
        public void Press(Action action)
        {
            switch (action)
            {
                case Action.Cast: VirtualControls.CastPressed = true; break;
                case Action.Cancel: VirtualControls.CancelPressed = true; break;
                case Action.Fly: VirtualControls.FlyPressed = true; VirtualControls.FlyHeld = true; break;
                case Action.Land: VirtualControls.DescendHeld = true; break;
                case Action.Blink: VirtualControls.BlinkPressed = true; break;
                case Action.FrostNova: VirtualControls.FrostNovaPressed = true; break;
                case Action.ChiBlast: VirtualControls.ChiBlastPressed = true; break;
                case Action.Restore: WorldManager.Instance?.RestoreScene(); break;
                case Action.Spell1: VirtualControls.SpellPressed = 0; break;
                case Action.Spell2: VirtualControls.SpellPressed = 1; break;
                case Action.Spell3: VirtualControls.SpellPressed = 2; break;
                case Action.Spell4: VirtualControls.SpellPressed = 3; break;
                case Action.Spell5: VirtualControls.SpellPressed = 4; break;
                case Action.SpellF: VirtualControls.SpellPressed = 5; break;
                case Action.SkillSet1: VirtualControls.SkillSetPressed = 0; break;
                case Action.SkillSet2: VirtualControls.SkillSetPressed = 1; break;
                case Action.SkillSet3: VirtualControls.SkillSetPressed = 2; break;
                case Action.World: WorldManager.Instance.WorldPickerOpen = !WorldManager.Instance.WorldPickerOpen; break;
                case Action.Character: WorldManager.Instance?.SwitchCharacter(); break;
                case Action.Help: if (WorldManager.Instance) WorldManager.Instance.HelpOpen = !WorldManager.Instance.HelpOpen; break;
                case Action.Settings: if (WorldManager.Instance) WorldManager.Instance.SettingsOpen = !WorldManager.Instance.SettingsOpen; break;
                case Action.Language: Spellscape.Core.Localization.CycleLanguage(); break;
            }
        }
    }

    // Pasang di setiap tombol. Tahan = terus mengisi input (untuk Fly/Land/Restore).
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public MobileHUD hud;
        public MobileHUD.Action action;
        public bool holdContinuously; // true untuk Land (turun) dan Fly (naik)

        bool _down;

        public void OnPointerDown(PointerEventData e)
        {
            _down = true;
            hud.Press(action);
        }

        public void OnPointerUp(PointerEventData e) => _down = false;

        void Update()
        {
            if (_down && holdContinuously) hud.Press(action);
        }
    }
}
