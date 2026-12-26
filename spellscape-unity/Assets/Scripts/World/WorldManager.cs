using UnityEngine;
using Spellscape.Input;
using Spellscape.Core;

namespace Spellscape.World
{
    // Lima dunia (T pilih), ganti karakter (U), pulihkan scene (tahan L),
    // bantuan (H), pengaturan (Esc), bahasa (F9 en/ja/zh).
    // Nama dunia & boss masih placeholder: isi sesuai build asli.
    public class WorldManager : MonoBehaviour
    {
        public static WorldManager Instance { get; private set; }

        public string[] worldNames = { "World 1", "World 2", "World 3", "World 4", "World 5" };
        public int CurrentWorld { get; private set; }
        public bool GroundInverted { get; private set; }
        public float restoreHoldSeconds = 1.5f;

        public GameObject[] worldRoots;
        public GameObject[] characters;
        public int CurrentCharacter { get; private set; }

        public bool HelpOpen { get; set; }
        public bool SettingsOpen { get; set; }
        public bool WorldPickerOpen { get; set; }

        public System.Action<bool> OnRestoreHold;
        float _restoreHeld;

        void Awake() => Instance = this;

        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.tKey.wasPressedThisFrame) WorldPickerOpen = !WorldPickerOpen;
                if (kb.uKey.wasPressedThisFrame) SwitchCharacter();
                if (kb.hKey.wasPressedThisFrame) HelpOpen = !HelpOpen;
                if (kb.escapeKey.wasPressedThisFrame) SettingsOpen = !SettingsOpen;
                if (kb.f9Key.wasPressedThisFrame) Localization.CycleLanguage();
            }

            bool lHeld = kb != null && kb.lKey.isPressed;
            _restoreHeld = lHeld ? _restoreHeld + Time.deltaTime : 0f;
            OnRestoreHold?.Invoke(_restoreHeld / restoreHoldSeconds >= 1f);
            if (_restoreHeld >= restoreHoldSeconds) { RestoreScene(); _restoreHeld = 0f; }
        }

        // Dipanggil dari HUD mobile.
        public void SelectWorld(int index)
        {
            CurrentWorld = Mathf.Clamp(index, 0, worldNames.Length - 1);
            for (int i = 0; i < (worldRoots?.Length ?? 0); i++)
                worldRoots[i].SetActive(i == CurrentWorld);
            WorldPickerOpen = false;
        }

        public void SwitchCharacter()
        {
            if (characters == null || characters.Length == 0) return;
            CurrentCharacter = (CurrentCharacter + 1) % characters.Length;
            for (int i = 0; i < characters.Length; i++)
                characters[i].SetActive(i == CurrentCharacter);
        }

        public void ToggleGroundInvert() => GroundInverted = !GroundInverted;

        public void RestoreScene()
        {
            // Pulihkan kota yang terbelah/hancur ke kondisi awal dunia aktif.
            CityDestruction.RestoreAll();
            GroundInverted = false;
        }
    }
}
