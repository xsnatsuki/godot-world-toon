using UnityEngine;

// SpellscapeBootstrap ----------------------------------------------------------
// Entry point and traffic controller. The scene contains one
// SpellscapeBootstrap object; if the scene is ever empty, a
// RuntimeInitializeOnLoadMethod creates one anyway, so pressing Play (or
// building the APK) always boots the whole sandbox: player, roam camera,
// current world, spell system, HUD/touch UI and synthesised SFX.
// Keyboard routing mirrors the original tips exactly:
//   WASD/Space/E/Shift/C movement & flight (PlayerController)
//   1-5/F select, LMB cast, RMB cancel, Q Frost Nova
//   Scroll (with Ctrl, or while a panel is open) / F1-F3 skill sets, Tab wheel
//   R tap = Chi ice/fire, R hold = invert/rotate ground, R double-tap = Frost
//   T world, U character, hold L restore, H help, Esc settings, F9 language
public class SpellscapeBootstrap : MonoBehaviour
{
    public static SpellscapeBootstrap Instance { get; private set; }

    public PlayerController Player;
    public RoamCamera CameraRig;
    public WorldBuilder World;
    public SpellSystem Spells;
    public MobileUI UI;
    public Camera MainCameraComp;
    public Light SunLight;

    public int Language { get; private set; }
    public int SetIndex { get; private set; }
    public int SelectedSlot { get; private set; }
    public int WorldIndex { get; private set; }
    public int CharacterIndex { get; private set; }
    public int QualityIndex { get; private set; }
    public float PerfScale { get; private set; } = 1f;
    public bool ChiIsIce { get; private set; } = true;

    private static readonly SpellDef _frostNova = SpellDef.FrostNova();
    public SpellDef FrostNovaSpell { get { return _frostNova; } }

    private SpellDef[][] _spellSets;
    private bool _uiRestoreHeld;
    private float _restoreHoldT;
    private float _rDownTime;
    private float _lastRTapTime = -10f;
    private bool _rPendingElement;
    private bool _rGroundToggled;

    public SpellDef[] CurrentSetSpells
    {
        get { return _spellSets != null ? _spellSets[Mathf.Clamp(SetIndex, 0, 2)] : new SpellDef[0]; }
    }

    public SpellDef CurrentSpell
    {
        get
        {
            if (SelectedSlot == 9) return _frostNova;
            var set = CurrentSetSpells;
            if (set == null || set.Length == 0) return _frostNova;
            return set[Mathf.Clamp(SelectedSlot, 0, set.Length - 1)];
        }
    }

    public WorldDef CurrentWorldDef
    {
        get { return World != null ? World.Current : null; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (Instance != null) return;
        if (FindObjectOfType<SpellscapeBootstrap>() != null) return;
        var go = new GameObject("SpellscapeBootstrap");
        go.AddComponent<SpellscapeBootstrap>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        _spellSets = SpellDef.BuildSets();
        SetIndex = 0;
        SelectedSlot = 0;
        WorldIndex = 0;
        CharacterIndex = 0;
        ChiIsIce = true;

        if (PlayerPrefs.HasKey("spellscape_lang"))
        {
            Language = PlayerPrefs.GetInt("spellscape_lang", 0);
        }
        else if (Application.systemLanguage == SystemLanguage.Japanese) Language = 1;
        else if (Application.systemLanguage == SystemLanguage.Chinese || Application.systemLanguage == SystemLanguage.ChineseSimplified || Application.systemLanguage == SystemLanguage.ChineseTraditional) Language = 2;
        else Language = 0;

        int mem = SystemInfo.systemMemorySize;
        PerfScale = mem > 0 && mem < 3000 ? 0.6f : (mem > 0 && mem < 4500 ? 0.8f : 1f);

        QualityIndex = PlayerPrefs.GetInt("spellscape_quality", Application.isMobilePlatform ? 1 : 2);

        // Sound first (its Awake publishes SoundFX.Instance).
        var soundGo = new GameObject("SoundRoot");
        soundGo.transform.SetParent(transform, false);
        soundGo.AddComponent<SoundFX>();

        // Player.
        var playerGo = new GameObject("Player");
        playerGo.transform.SetParent(transform, false);
        playerGo.transform.position = new Vector3(0f, 1f, 16f);
        playerGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        Player = playerGo.AddComponent<PlayerController>();

        // Camera (reuse the scene camera when there is one).
        GameObject camGo = Camera.main != null ? Camera.main.gameObject : null;
        if (camGo == null)
        {
            camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
        }
        camGo.transform.SetParent(transform, false);
        MainCameraComp = camGo.GetComponent<Camera>();
        CameraRig = camGo.GetComponent<RoamCamera>();
        if (CameraRig == null) CameraRig = camGo.AddComponent<RoamCamera>();
        CameraRig.Target = Player.transform;
        CameraRig.Sensitivity = PlayerPrefs.GetFloat("spellscape_sens", 1f);
        CameraRig.InvertY = PlayerPrefs.GetInt("spellscape_inverty", 0) != 0;
        Player.CameraRig = CameraRig;

        // Sun.
        SunLight = FindDirectionalLight();
        if (SunLight == null)
        {
            var sunGo = new GameObject("Directional Light");
            sunGo.transform.SetParent(transform, false);
            sunGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            SunLight = sunGo.AddComponent<Light>();
            SunLight.type = LightType.Directional;
            SunLight.intensity = 1.1f;
            SunLight.shadows = LightShadows.Hard;
        }

        // World + spells.
        var worldGo = new GameObject("WorldBuilder");
        worldGo.transform.SetParent(transform, false);
        World = worldGo.AddComponent<WorldBuilder>();

        var spellGo = new GameObject("SpellSystem");
        spellGo.transform.SetParent(transform, false);
        Spells = spellGo.AddComponent<SpellSystem>();
        Spells.Player = Player;
        Spells.CameraRig = CameraRig;

        // UI last: its Awake reads Language / set state from here.
        var uiGo = new GameObject("MobileUI");
        uiGo.transform.SetParent(transform, false);
        UI = uiGo.AddComponent<MobileUI>();
        UI.Player = Player;

        ApplyQuality(QualityIndex, false);
        LoadWorldInternal(0, false);
        UI.RefreshSkillBar();
    }

    private static Light FindDirectionalLight()
    {
        var lights = FindObjectsOfType<Light>();
        for (int i = 0; i < lights.Length; i++)
            if (lights[i] != null && lights[i].type == LightType.Directional) return lights[i];
        return null;
    }

    private void Start()
    {
        if (UI != null) UI.ShowToast(SpellscapeLocalizer.Get("welcome", Language));
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------ state actions (shared by keys + UI)
    public void SelectSpellSlot(int slot)
    {
        if (slot != 9 && (slot < 0 || slot > 6)) return;
        SelectedSlot = slot;
        if (UI != null) UI.RefreshSkillBar();
        SoundFX.Play("click");
    }

    public void SetSkillSet(int index)
    {
        SetIndex = Mathf.Clamp(index, 0, 2);
        if (UI != null)
        {
            UI.RefreshSkillBar();
            UI.ShowToast(SpellscapeLocalizer.Get("skillset", Language) + " " + (SetIndex + 1));
        }
        SoundFX.Play("click");
    }

    public void CycleSkillSet(int dir)
    {
        int next = ((SetIndex + dir) % 3 + 3) % 3;
        SetSkillSet(next);
    }

    public void ToggleChiElement()
    {
        ChiIsIce = !ChiIsIce;
        SoundFX.Play("click");
        if (UI != null)
        {
            UI.ShowToast(SpellscapeLocalizer.Get("chiblastmode", Language) + ": " + SpellscapeLocalizer.Get(ChiIsIce ? "ice" : "fire", Language));
            UI.RefreshSkillBar();
        }
    }

    public void ToggleGroundInvert()
    {
        if (World == null) return;
        if (World.Current != null && World.Current.IsRing)
        {
            if (UI != null)
                UI.ShowToast(Language == 1 ? "環世界の地面は反転できません。" : (Language == 2 ? "环世界的地面无法翻转。" : "The Ring World ground won't invert."));
            return;
        }
        bool inverted = !World.GroundInverted;
        World.SetGroundInverted(inverted);
        SoundFX.Play("boom");
        if (UI != null) UI.ShowToast(SpellscapeLocalizer.Get(inverted ? "groundinverted" : "groundnormal", Language));
        if (Player != null && Spells != null)
            Spells.SpawnEffect(Player.transform.position + Vector3.up, new Color(0.85f, 0.7f, 0.4f), 3.5f, 0.6f, true);
    }

    public void LoadWorldByIndex(int index)
    {
        LoadWorldInternal(index, true);
    }

    private void LoadWorldInternal(int index, bool announce)
    {
        WorldIndex = Mathf.Clamp(index, 0, WorldDef.Worlds.Length - 1);
        World.Build(WorldIndex);
        if (Player != null)
        {
            Player.SetSpawnPoint(World.SpawnPosition);
            Player.Respawn();
        }
        if (CameraRig != null) CameraRig.SnapBehindPlayer();
        if (announce && UI != null && World.Current != null)
        {
            UI.ShowToast(World.Current.GetName(Language));
            SoundFX.Play("waygate");
        }
    }

    public void NextCharacter()
    {
        CharacterIndex = (CharacterIndex + 1) % CharacterDef.Characters.Length;
        if (Player != null) Player.ApplyCharacter(CharacterIndex);
        SoundFX.Play("click");
        if (UI != null)
        {
            UI.ShowToast(SpellscapeLocalizer.Get("character", Language) + ": " + CharacterDef.Characters[CharacterIndex].Name);
            UI.RefreshTexts();
        }
    }

    public void CycleLanguage()
    {
        Language = (Language + 1) % 3;
        PlayerPrefs.SetInt("spellscape_lang", Language);
        if (UI != null)
        {
            UI.SetLanguage(Language);
            UI.ShowToast(SpellscapeLocalizer.LanguageNames[Language]);
        }
        SoundFX.Play("click");
    }

    public void RestoreScene()
    {
        if (World != null) World.RestoreAll();
        SoundFX.Play("restore");
        if (Spells != null && Player != null)
            Spells.SpawnEffect(Player.transform.position + Vector3.up * 1.2f, new Color(0.45f, 0.85f, 1f), 5f, 0.7f, true);
        if (UI != null) UI.ShowToast(SpellscapeLocalizer.Get("restored", Language));
    }

    public void SetUIRestoreHeld(bool held)
    {
        _uiRestoreHeld = held;
    }

    public void BeginCastFromUI()
    {
        if (UI != null && UI.IsAnyPanelOpen) return;
        if (Spells != null) Spells.BeginCharge(CurrentSpell);
    }

    public void ReleaseCastFromUI()
    {
        if (Spells != null) Spells.ReleaseCast();
    }

    public void QuickCastFrost()
    {
        if (UI != null && UI.IsAnyPanelOpen) return;
        if (Spells != null) Spells.QuickCast(FrostNovaSpell);
    }

    // ------------------------------------------------------------ quality / resolution
    public void ApplyQualityPreference(int index)
    {
        QualityIndex = Mathf.Clamp(index, 0, 2);
        PlayerPrefs.SetInt("spellscape_quality", QualityIndex);
        ApplyQuality(QualityIndex, true);
        if (UI != null)
        {
            string[] names = { "Low", "Medium", "High" };
            UI.ShowToast(SpellscapeLocalizer.Get("quality", Language) + ": " + names[QualityIndex]);
        }
        SoundFX.Play("click");
    }

    private void ApplyQuality(int index, bool fromUser)
    {
        QualityIndex = Mathf.Clamp(index, 0, 2);
        float scale = 1f;
        switch (QualityIndex)
        {
            case 0:
                Application.targetFrameRate = 30;
                QualitySettings.SetQualityLevel(0, true);
                QualitySettings.shadows = ShadowQuality.Disable;
                QualitySettings.shadowDistance = 15f;
                QualitySettings.pixelLightCount = 0;
                QualitySettings.antiAliasing = 0;
                QualitySettings.masterTextureLimit = 2;
                scale = 0.6f;
                break;
            case 1:
                Application.targetFrameRate = 60;
                QualitySettings.SetQualityLevel(1, true);
                QualitySettings.shadows = ShadowQuality.HardOnly;
                QualitySettings.shadowDistance = 35f;
                QualitySettings.pixelLightCount = 1;
                QualitySettings.antiAliasing = 0;
                QualitySettings.masterTextureLimit = 1;
                scale = 0.8f;
                break;
            default:
                Application.targetFrameRate = 60;
                QualitySettings.SetQualityLevel(2, true);
                QualitySettings.shadows = ShadowQuality.AllShadows;
                QualitySettings.shadowDistance = 60f;
                QualitySettings.pixelLightCount = 2;
                QualitySettings.antiAliasing = Application.isMobilePlatform ? 0 : 2;
                QualitySettings.masterTextureLimit = 0;
                scale = 1f;
                break;
        }
        QualitySettings.vSyncCount = 0;

        // Cap the internal resolution on the phone (the original caps canvas
        // height at 1080; phones get 60-80% of native by default instead).
        if (Application.isMobilePlatform && Screen.width > 0 && Screen.height > 0)
        {
            int w = Mathf.Max(480, Mathf.RoundToInt(Screen.width * scale));
            int h = Mathf.Max(270, Mathf.RoundToInt(Screen.height * scale));
            Screen.SetResolution(w, h, true);
        }
    }

    // ------------------------------------------------------------ keyboard + mouse routing
    private void Update()
    {
        if (Spells == null || UI == null) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (UI.IsAnyPanelOpen) UI.ClosePanels();
            else UI.ToggleSettings();
        }
        if (Input.GetKeyDown(KeyCode.Tab)) UI.ToggleWheel();
        if (Input.GetKeyDown(KeyCode.H)) UI.ToggleHelp();
        if (Input.GetKeyDown(KeyCode.F9)) CycleLanguage();
        if (Input.GetKeyDown(KeyCode.T)) LoadWorldInternal((WorldIndex + 1) % WorldDef.Worlds.Length, true);
        if (Input.GetKeyDown(KeyCode.U)) NextCharacter();
        if (Input.GetKeyDown(KeyCode.F1)) SetSkillSet(0);
        if (Input.GetKeyDown(KeyCode.F2)) SetSkillSet(1);
        if (Input.GetKeyDown(KeyCode.F3)) SetSkillSet(2);

        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) SelectSpellSlot(1);
        if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) SelectSpellSlot(2);
        if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) SelectSpellSlot(3);
        if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) SelectSpellSlot(4);
        if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) SelectSpellSlot(5);
        if (Input.GetKeyDown(KeyCode.F)) SelectSpellSlot(6);

        float wheel = Input.mouseScrollDelta.y;
        bool wheelChangesSet = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || UI.IsAnyPanelOpen;
        if (Mathf.Abs(wheel) > 0.01f && wheelChangesSet) CycleSkillSet(wheel > 0f ? 1 : -1);

        if (Input.GetKeyDown(KeyCode.Q)) QuickCastFrost();
        if (Input.GetKeyDown(KeyCode.C) && Player != null) Player.Blink();

        // R: tap = Chi element, double-tap = Frost Nova, hold = invert ground.
        if (Input.GetKeyDown(KeyCode.R))
        {
            if (Time.time - _lastRTapTime < 0.45f)
            {
                QuickCastFrost();
                _rPendingElement = false;
                _lastRTapTime = -10f;
            }
            else
            {
                _rPendingElement = true;
                _rGroundToggled = false;
                _rDownTime = Time.time;
            }
        }
        if (Input.GetKey(KeyCode.R) && _rPendingElement && !_rGroundToggled && Time.time - _rDownTime > 0.65f)
        {
            _rGroundToggled = true;
            _rPendingElement = false;
            _lastRTapTime = Time.time;
            ToggleGroundInvert();
        }
        if (Input.GetKeyUp(KeyCode.R))
        {
            if (_rPendingElement) ToggleChiElement();
            _rPendingElement = false;
            _lastRTapTime = Time.time;
        }

        // Hold L (or the Restore button) to rebuild the scene.
        bool restoreHeld = Input.GetKey(KeyCode.L) || _uiRestoreHeld;
        if (restoreHeld)
        {
            _restoreHoldT += Time.deltaTime;
            UI.SetCharge(Mathf.Clamp01(_restoreHoldT / 1f), true);
            if (_restoreHoldT >= 1f)
            {
                _restoreHoldT = -1f; // require another second before any repeat
                RestoreScene();
            }
        }
        else if (_restoreHoldT > -0.5f)
        {
            _restoreHoldT = 0f;
            if (!Spells.IsCharging) UI.SetCharge(0f, false);
        }

        // Mouse cast only from a real mouse (touches use the CAST button;
        // touch-as-mouse emulation would otherwise fire when starting a
        // camera drag on the right side of the screen).
        if (Input.touchCount == 0)
        {
            if (Input.GetMouseButtonDown(0) && !UI.IsAnyPanelOpen && !UI.PointerOverUI() && !UI.JoyActive)
                BeginCastFromUI();
            if (Input.GetMouseButtonUp(0))
                ReleaseCastFromUI();
        }
        if (Input.GetMouseButtonDown(1) && Spells.IsCharging) Spells.CancelCharge();
    }
}
