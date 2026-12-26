using UnityEngine;
using Spellscape.Input;
using Spellscape.World;

namespace Spellscape.Gameplay
{
    // 6 slot spell (1-5 + F), 3 set skill (scroll / F1-F3), klik kiri cast,
    // klik kanan batal, Q Frost Nova, R Chi Blast.
    // CATATAN: detail efek/cooldown/damage masih placeholder; sesuaikan dengan build asli.
    public class SpellCaster : MonoBehaviour
    {
        public const int SpellSlots = 6;
        public const int SkillSets = 3;

        public string[] spellNames = { "Spell 1", "Spell 2", "Spell 3", "Spell 4", "Spell 5", "Spell F" };
        public int ActiveSet { get; private set; }
        public int ActiveSpell { get; private set; }
        public bool WheelOpen => VirtualControls.SpellWheelHeld;

        public float frostNovaCooldown = 8f;
        float _novaCooldownLeft;

        public System.Action<string> OnCast;

        void Update()
        {
            _novaCooldownLeft = Mathf.Max(0, _novaCooldownLeft - Time.deltaTime);

            if (VirtualControls.SkillSetScroll != 0)
                ActiveSet = (ActiveSet + VirtualControls.SkillSetScroll + SkillSets) % SkillSets;
            if (VirtualControls.SkillSetPressed >= 0)
                ActiveSet = VirtualControls.SkillSetPressed;

            if (VirtualControls.SpellPressed >= 0)
                ActiveSpell = VirtualControls.SpellPressed;

            if (VirtualControls.CancelPressed)
                OnCast?.Invoke("cancel");

            if (VirtualControls.CastPressed)
                Cast(ActiveSpell);

            if (VirtualControls.FrostNovaPressed && _novaCooldownLeft <= 0f)
            {
                _novaCooldownLeft = frostNovaCooldown;
                OnCast?.Invoke("frost_nova");
            }

            if (VirtualControls.ChiBlastPressed)
            {
                OnCast?.Invoke("chi_blast");
                WorldManager.Instance?.ToggleGroundInvert(); // placeholder: rotasi/invert tanah
            }
        }

        public float NovaCooldownLeft => _novaCooldownLeft;

        void Cast(int slot)
        {
            // Set skill berpengaruh pada variasi spell per slot.
            string id = $"set{ActiveSet + 1}_{spellNames[Mathf.Clamp(slot, 0, SpellSlots - 1)]}";
            OnCast?.Invoke(id);
        }
    }
}
