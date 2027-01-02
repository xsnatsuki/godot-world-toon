using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// MobileUI ---------------------------------------------------------------------
// All HUD / touch controls, built in code (no prefabs to break):
//   * top-left HP/MP/stamina bars + selected spell / world
//   * boss HP bar, charge bar, toast line
//   * bottom skill bar: Attack, 1-5, F and the SET cycle button
//   * right cluster: CAST (hold to charge), CANCEL, FLY / LAND (hold),
//     BLINK, FROST
//   * floating joystick on the left: appears only where the finger lands,
//     push to the edge to sprint. Camera drag is handled on the right half
//     by RoamCamera (touches on buttons are left alone).
// Panels (menu / help / settings / spell wheel) are in MobileUIPanels.cs.
public partial class MobileUI : MonoBehaviour
{
    public PlayerController Player;

    public Vector2 JoyVector { get; private set; }
    public float JoyMagnitude { get; private set; }
    public bool JoyActive { get; private set; }
    public bool FlyHeld { get; private set; }
    public bool DescendHeld { get; private set; }
    public bool IsAnyPanelOpen { get { return PanelOpen(_menuPanel) || PanelOpen(_helpPanel) || PanelOpen(_settingsPanel) || PanelOpen(_wheelPanel); } }

    private SpellscapeBootstrap _boot;
    private Canvas _canvas;
    private RectTransform _rootRect;
    private int _lang;
    private Font _font;

    private readonly Dictionary<Text, string> _labelKeys = new Dictionary<Text, string>();
    private readonly List<Action> _refreshers = new List<Action>();

    private RectTransform _hpFill, _mpFill, _stFill;
    private Text _spellInfoText;
    private string _spellInfoCache = "";
    private GameObject _bossBarRoot;
    private Text _bossNameText;
    private RectTransform _bossFill;
    private BossEncounter _bossRef;
    private float _bossBarUntil;
    private GameObject _chargeRoot;
    private RectTransform _chargeFill;
    private Text _toastText;
    private CanvasGroup _toastGroup;
    private float _toastUntil;

    private Transform _skillSlotRoot;
    private readonly List<GameObject> _skillButtons = new List<GameObject>();
    private Text _setButtonText;
    private Text _langButtonText;

    private RectTransform _joyBaseRect, _joyKnobRect;
    private int _joyPointerId = -99;
    private Vector2 _joyOriginLocal;
    private const float JoyRadius = 85f;

    private GameObject _menuPanel, _helpPanel, _settingsPanel, _wheelPanel;
    private Text _wheelInfoText;
    private Transform _wheelContent;
    private readonly List<GameObject> _wheelButtons = new List<GameObject>();
    private Slider _sensSlider, _volSlider;
    private Toggle _invertToggle;
    private readonly List<Action> _menuRefreshers = new List<Action>();

    private bool _castButtonHeld;

    private SpellscapeBootstrap Boot
    {
        get { return _boot != null ? _boot : (_boot = SpellscapeBootstrap.Instance); }
    }

    private string L(string key)
    {
        if (key != null && key.StartsWith("lit:")) return key.Substring(4);
        return SpellscapeLocalizer.Get(key, _lang);
    }

    private static bool PanelOpen(GameObject p) { return p != null && p.activeSelf; }

    // ------------------------------------------------------------ bootstrap
    private void Awake()
    {
        _boot = SpellscapeBootstrap.Instance;
        _lang = _boot != null ? _boot.Language : PlayerPrefs.GetInt("spellscape_lang", 0);
        _font = ProceduralFactory.FontFor(_lang);

        // Buttons/sliders/scroll views are dead without an EventSystem in the
        // scene — create one (legacy input module matches the Input Manager
        // setting) so touch/mouse hits reach the UI.
        if (FindObjectOfType<EventSystem>() == null)
        {
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();
        }

        var go = new GameObject("SpellscapeCanvas");
        go.transform.SetParent(transform, false);
        _canvas = go.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 100;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        _rootRect = (RectTransform)go.transform;

        BuildHud();
        BuildSkillBar();
        BuildActionButtons();
        BuildJoystickVisuals();
        BuildPanels();
    }

    // ------------------------------------------------------------ rect/text/button helpers
    private RectTransform Abs(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color, bool raycast = true, bool circle = false)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        if (color.a > 0.001f || raycast)
        {
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            if (circle) img.sprite = ProceduralFactory.CircleSprite();
        }
        return rt;
    }

    private static void SetAbs(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private Text MakeText(Transform parent, string keyOrLit, int fontSize, Color color, TextAnchor align = TextAnchor.MiddleCenter, bool outline = false)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var t = go.AddComponent<Text>();
        t.font = _font;
        t.text = L(keyOrLit);
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.raycastTarget = false;
        _labelKeys[t] = keyOrLit;
        if (outline)
        {
            var ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.65f);
            ol.effectDistance = new Vector2(1.2f, -1.2f);
        }
        return t;
    }

    private static readonly Color BtnBg = new Color(0.05f, 0.09f, 0.14f, 0.8f);
    private static readonly Color BtnText = new Color(0.86f, 0.97f, 1f);

    private Button MakeButton(Transform parent, string name, string keyOrLit, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Action onClick, int fontSize = 16, Color? bg = null)
    {
        var rt = Abs(parent, name, anchor, anchor, pivot, pos, size, bg ?? BtnBg);
        var img = rt.GetComponent<Image>();
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.normalColor = bg ?? BtnBg;
        colors.highlightedColor = new Color(colors.normalColor.r * 1.35f, colors.normalColor.g * 1.35f, colors.normalColor.b * 1.35f, colors.normalColor.a);
        colors.pressedColor = new Color(colors.normalColor.r * 0.75f, colors.normalColor.g * 0.9f, colors.normalColor.b * 1.15f, colors.normalColor.a);
        colors.selectedColor = colors.normalColor;
        btn.colors = colors;
        btn.onClick.AddListener(delegate { SoundFX.Play("click"); if (onClick != null) onClick(); });
        var label = MakeText(rt, keyOrLit, fontSize, BtnText);
        return btn;
    }

    private RectTransform MakeHoldButton(Transform parent, string name, string keyOrLit, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Action onDown, Action onUp, int fontSize = 16, Color? bg = null)
    {
        var rt = Abs(parent, name, anchor, anchor, pivot, pos, size, bg ?? BtnBg);
        MakeText(rt, keyOrLit, fontSize, BtnText);
        var trigger = rt.gameObject.AddComponent<EventTrigger>();
        var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        down.callback.AddListener(delegate (BaseEventData data) { if (onDown != null) onDown(); });
        trigger.triggers.Add(down);
        var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        up.callback.AddListener(delegate (BaseEventData data) { if (onUp != null) onUp(); });
        trigger.triggers.Add(up);
        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(delegate (BaseEventData data) { if (onUp != null) onUp(); });
        trigger.triggers.Add(exit);
        return rt;
    }

    // ------------------------------------------------------------ HUD
    private void BuildHud()
    {
        var tl = Abs(_rootRect, "TopLeftHud", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(14f, -12f), new Vector2(272f, 104f), new Color(0f, 0f, 0f, 0f), false);

        _hpFill = MakeBar(tl, "HP", 0, new Color(0.35f, 0.95f, 0.45f));
        _mpFill = MakeBar(tl, "MP", 1, new Color(0.35f, 0.65f, 1f));
        _stFill = MakeBar(tl, "ST", 2, new Color(1f, 0.8f, 0.3f));

        _spellInfoText = MakeText(tl, "lit:", 15, new Color(0.85f, 0.97f, 1f), TextAnchor.UpperLeft, true);
        SetAbs(_spellInfoText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -68f), new Vector2(272f, 36f));

        // Boss bar (top centre).
        var bossRoot = Abs(_rootRect, "BossBar", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -10f), new Vector2(440f, 46f), new Color(0.03f, 0.05f, 0.09f, 0.6f), false);
        _bossBarRoot = bossRoot.gameObject;
        _bossNameText = MakeText(bossRoot, "lit:", 15, new Color(1f, 0.9f, 0.75f), TextAnchor.MiddleCenter, true);
        SetAbs(_bossNameText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -3f), new Vector2(440f, 19f));
        var bossBg = Abs(bossRoot, "BossBarBg", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -26f), new Vector2(400f, 12f), new Color(0f, 0f, 0f, 0.55f), false);
        _bossFill = Abs(bossBg, "BossFill", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(200f, 0f), new Vector2(400f, 12f), new Color(0.95f, 0.35f, 0.3f), false);
        _bossBarRoot.SetActive(false);

        // Charge bar (above the skill bar).
        var chargeRoot = Abs(_rootRect, "ChargeBar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 132f), new Vector2(260f, 12f), new Color(0f, 0f, 0f, 0.5f), false);
        _chargeRoot = chargeRoot.gameObject;
        _chargeFill = Abs(chargeRoot, "ChargeFill", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(130f, 0f), new Vector2(260f, 12f), new Color(0.5f, 0.95f, 1f), false);
        _chargeFill.localScale = new Vector3(0f, 1f, 1f);
        _chargeRoot.SetActive(false);

        // Toast (top centre, below the boss bar).
        var toastRoot = Abs(_rootRect, "Toast", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -66f), new Vector2(680f, 32f), new Color(0f, 0f, 0f, 0f), false);
        _toastGroup = toastRoot.gameObject.AddComponent<CanvasGroup>();
        _toastGroup.alpha = 0f;
        _toastText = MakeText(toastRoot, "lit:", 17, new Color(0.85f, 0.97f, 1f), TextAnchor.MiddleCenter, true);

        // Top-right buttons.
        MakeButton(_rootRect, "MenuBtn", "menu", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(64f, 42f),
            delegate { ToggleMenu(); }, 15);
        MakeButton(_rootRect, "HelpBtn", "help", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-84f, -12f), new Vector2(64f, 42f),
            delegate { ToggleHelp(); }, 15);
        MakeButton(_rootRect, "SettingsBtn", "settings", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-156f, -12f), new Vector2(72f, 42f),
            delegate { ToggleSettings(); }, 13);
        var langBtn = MakeButton(_rootRect, "LangBtn", "lit:EN", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-236f, -12f), new Vector2(72f, 42f),
            delegate { if (Boot != null) Boot.CycleLanguage(); }, 15);
        _langButtonText = langBtn.GetComponentInChildren<Text>();
        _refreshers.Add(delegate { if (_langButtonText != null) _langButtonText.text = new[] { "EN", "JA", "ZH" }[Mathf.Clamp(_lang, 0, 2)]; });
    }

    private RectTransform MakeBar(Transform parent, string label, int row, Color fillColor)
    {
        float y = -4f - row * 22f;
        var bg = Abs(parent, "Bar_" + label, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, y), new Vector2(206f, 13f), new Color(0f, 0f, 0f, 0.5f), false);
        var fill = Abs(bg, "Fill", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(103f, 0f), new Vector2(206f, 13f), fillColor, false);
        var txt = MakeText(parent, "lit:" + label, 11, new Color(0.9f, 0.95f, 1f), TextAnchor.MiddleLeft, true);
        SetAbs(txt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(212f, y - 1f), new Vector2(34f, 14f));
        return fill;
    }

    // ------------------------------------------------------------ skill bar
    private void BuildSkillBar()
    {
        var root = Abs(_rootRect, "SkillBar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 10f), new Vector2(796f, 60f), new Color(0f, 0f, 0f, 0f), false);

        var setBtn = MakeButton(root, "SetBtn", "lit:SET 1 >", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 4f), new Vector2(88f, 52f),
            delegate { if (Boot != null) Boot.CycleSkillSet(1); }, 14, new Color(0.08f, 0.14f, 0.22f, 0.85f));
        _setButtonText = setBtn.GetComponentInChildren<Text>();

        _skillSlotRoot = Abs(root, "Slots", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(96f, 4f), new Vector2(700f, 52f), new Color(0f, 0f, 0f, 0f), false).transform;
    }

    public void RefreshSkillBar()
    {
        if (_skillSlotRoot == null) return;
        for (int i = 0; i < _skillButtons.Count; i++)
            if (_skillButtons[i] != null) Destroy(_skillButtons[i]);
        _skillButtons.Clear();
        if (_setButtonText != null && Boot != null) _setButtonText.text = "SET " + (Boot.SetIndex + 1) + " >";
        if (Boot == null) return;

        var spells = Boot.CurrentSetSpells;
        if (spells == null) return;
        const float slotW = 92f, gap = 6f;
        float totalW = spells.Length * slotW + (spells.Length - 1) * gap;
        string[] keys = { "ATK", "1", "2", "3", "4", "5", "F" };
        for (int i = 0; i < spells.Length; i++)
        {
            var def = spells[i];
            int captured = i;
            string label = keys[i] + "\n" + def.ShortName;
            if (def.Id == "chi_blast") label += Boot.ChiIsIce ? " ICE" : " FIRE";
            bool selected = (Boot.SelectedSlot == i);
            Color bg = selected ? new Color(0.72f, 0.52f, 0.12f, 0.95f) : BtnBg;
            float x = -totalW * 0.5f + slotW * 0.5f + i * (slotW + gap);
            var btn = MakeButton(_skillSlotRoot, "Slot" + i, "lit:" + label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 0f), new Vector2(slotW, 52f),
                delegate { if (Boot != null) Boot.SelectSpellSlot(captured); }, 13, bg);
            _skillButtons.Add(btn.gameObject);
        }
    }

    // ------------------------------------------------------------ right action cluster
    private void BuildActionButtons()
    {
        var cluster = Abs(_rootRect, "ActionCluster", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-12f, 84f), new Vector2(204f, 222f), new Color(0f, 0f, 0f, 0f), false);
        Vector2 a = new Vector2(1f, 0f); // children anchored to bottom-right of cluster

        MakeHoldButton(cluster, "CastBtn", "cast", a, a, new Vector2(-6f, 6f), new Vector2(92f, 92f),
            delegate { _castButtonHeld = true; if (Boot != null) Boot.BeginCastFromUI(); },
            delegate { if (_castButtonHeld) { _castButtonHeld = false; if (Boot != null) Boot.ReleaseCastFromUI(); } },
            20, new Color(0.5f, 0.36f, 0.08f, 0.92f));

        var flyBtn = MakeHoldButton(cluster, "FlyBtn", "fly", a, a, new Vector2(-106f, 30f), new Vector2(92f, 56f),
            delegate { FlyHeld = true; if (Boot != null && Boot.Player != null) Boot.Player.ToggleFlyFromButton(); },
            delegate { FlyHeld = false; }, 16, new Color(0.1f, 0.3f, 0.45f, 0.9f));
        var flyText = flyBtn.GetComponentInChildren<Text>();
        _refreshers.Add(delegate
        {
            if (flyText == null) return;
            bool flying = Boot != null && Boot.Player != null && Boot.Player.Flying;
            flyText.text = flying ? (L("fly") + " ^") : (L("fly") + " ^");
        });

        MakeHoldButton(cluster, "LandBtn", "land", a, a, new Vector2(-106f, 94f), new Vector2(92f, 46f),
            delegate { DescendHeld = true; },
            delegate { DescendHeld = false; }, 15);

        MakeButton(cluster, "BlinkBtn", "blink", a, a, new Vector2(-6f, 106f), new Vector2(92f, 56f),
            delegate { if (Boot != null && Boot.Player != null) Boot.Player.Blink(); }, 15);
        MakeButton(cluster, "FrostBtn", "frost", a, a, new Vector2(-106f, 148f), new Vector2(92f, 46f),
            delegate { if (Boot != null) Boot.QuickCastFrost(); }, 14, new Color(0.12f, 0.3f, 0.45f, 0.9f));
        MakeButton(cluster, "CancelBtn", "cancel", a, a, new Vector2(-6f, 170f), new Vector2(92f, 46f),
            delegate { if (Boot != null && Boot.Spells != null) Boot.Spells.CancelCharge(); }, 13);
    }

    // ------------------------------------------------------------ floating joystick visuals + polling
    private void BuildJoystickVisuals()
    {
        _joyBaseRect = Abs(_rootRect, "JoyBase", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(124f, 124f), new Color(1f, 1f, 1f, 0.16f), false, true);
        _joyKnobRect = Abs(_rootRect, "JoyKnob", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(56f, 56f), new Color(1f, 1f, 1f, 0.42f), false, true);
        _joyBaseRect.gameObject.SetActive(false);
        _joyKnobRect.gameObject.SetActive(false);
    }

    public bool PointerOverUI(int pointerId)
    {
        if (EventSystem.current == null) return false;
        return EventSystem.current.IsPointerOverGameObject(pointerId);
    }

    public bool PointerOverUI()
    {
        if (EventSystem.current == null) return false;
        return EventSystem.current.IsPointerOverGameObject();
    }

    private bool ScreenToLocal(Vector2 screenPos, out Vector2 local)
    {
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(_rootRect, screenPos, null, out local);
    }

    private void BeginJoystick(Vector2 screenPos, int pointerId)
    {
        Vector2 local;
        if (!ScreenToLocal(screenPos, out local)) return;
        JoyActive = true;
        _joyPointerId = pointerId;
        _joyOriginLocal = local;
        _joyBaseRect.anchoredPosition = local;
        _joyKnobRect.anchoredPosition = local;
        _joyBaseRect.gameObject.SetActive(true);
        _joyKnobRect.gameObject.SetActive(true);
        JoyVector = Vector2.zero;
        JoyMagnitude = 0f;
    }

    private void UpdateJoystick(Vector2 screenPos)
    {
        Vector2 local;
        if (!ScreenToLocal(screenPos, out local)) return;
        Vector2 delta = local - _joyOriginLocal;
        if (delta.magnitude > JoyRadius) delta = delta.normalized * JoyRadius;
        _joyKnobRect.anchoredPosition = _joyOriginLocal + delta;
        JoyVector = delta / JoyRadius;
        JoyMagnitude = Mathf.Clamp01(delta.magnitude / JoyRadius);
    }

    private void EndJoystick()
    {
        JoyActive = false;
        _joyPointerId = -99;
        JoyVector = Vector2.zero;
        JoyMagnitude = 0f;
        if (_joyBaseRect != null) _joyBaseRect.gameObject.SetActive(false);
        if (_joyKnobRect != null) _joyKnobRect.gameObject.SetActive(false);
    }

    private bool InJoystickZone(Vector2 screenPos)
    {
        return screenPos.x < Screen.width * 0.45f && screenPos.y < Screen.height * 0.78f;
    }

    private void PollJoystick()
    {
        // Touch (primary).
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            if (t.phase == TouchPhase.Began)
            {
                if (!JoyActive && InJoystickZone(t.position) && !PointerOverUI(t.fingerId))
                    BeginJoystick(t.position, t.fingerId);
            }
            else if (t.fingerId == _joyPointerId)
            {
                if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary) UpdateJoystick(t.position);
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) EndJoystick();
            }
        }
        if (Input.touchCount == 0 && _joyPointerId >= 0 && _joyPointerId != -2) EndJoystick();

        // Mouse fallback for desktop testing.
        if (_joyPointerId == -2)
        {
            if (Input.GetMouseButtonUp(0)) EndJoystick();
            else if (Input.GetMouseButton(0)) UpdateJoystick(new Vector2(Input.mousePosition.x, Input.mousePosition.y));
        }
        else if (!_joyPointerId.Equals(-99) && Input.touchCount == 0 && _joyPointerId != -2)
        {
            EndJoystick();
        }
        else if (_joyPointerId == -99 && Input.touchCount == 0 && Input.GetMouseButtonDown(0))
        {
            Vector2 mp = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
            if (InJoystickZone(mp) && !PointerOverUI()) BeginJoystick(mp, -2);
        }
    }

    // ------------------------------------------------------------ public surface used by Bootstrap/gameplay
    public void SetCharge(float value, bool show)
    {
        if (_chargeRoot != null) _chargeRoot.SetActive(show);
        if (_chargeFill != null) _chargeFill.localScale = new Vector3(Mathf.Clamp01(value), 1f, 1f);
    }

    public void ShowToast(string message)
    {
        if (_toastText != null) _toastText.text = message;
        if (_toastGroup != null) _toastGroup.alpha = 1f;
        _toastUntil = Time.time + 2.4f;
    }

    public void ShowBossBar(BossEncounter boss)
    {
        if (boss == null) return;
        _bossRef = boss;
        if (_bossBarRoot != null) _bossBarRoot.SetActive(true);
        if (_bossNameText != null) _bossNameText.text = boss.BossName;
        _bossBarUntil = Time.time + 6f;
    }

    public void SetLanguage(int lang)
    {
        _lang = lang;
        _font = ProceduralFactory.FontFor(lang);
        foreach (var kv in _labelKeys)
        {
            if (kv.Key == null) continue;
            kv.Key.font = _font;
            kv.Key.text = L(kv.Value);
        }
        for (int i = 0; i < _refreshers.Count; i++) _refreshers[i]();
        for (int i = 0; i < _menuRefreshers.Count; i++) _menuRefreshers[i]();
        RefreshSkillBar();
        if (PanelOpen(_wheelPanel)) RebuildWheel();
    }

    public void RefreshTexts()
    {
        SetLanguage(_lang);
    }

    private void Update()
    {
        if (Player == null && Boot != null) Player = Boot.Player;
        if (Player != null)
        {
            if (_hpFill != null) _hpFill.localScale = new Vector3(Player.Health01, 1f, 1f);
            if (_mpFill != null) _mpFill.localScale = new Vector3(Player.Mana01, 1f, 1f);
            if (_stFill != null) _stFill.localScale = new Vector3(Player.Stamina01, 1f, 1f);
        }

        if (Boot != null && _spellInfoText != null)
        {
            var def = Boot.CurrentSpell;
            if (def != null)
            {
                string info = (Boot.SetIndex + 1) + " · " + def.GetName(_lang);
                if (def.Id == "chi_blast") info += " [" + L(Boot.ChiIsIce ? "ice" : "fire") + "]";
                var world = Boot.CurrentWorldDef;
                if (world != null) info += "  ·  " + world.GetName(_lang);
                if (info != _spellInfoCache)
                {
                    _spellInfoCache = info;
                    _spellInfoText.text = info;
                }
            }
        }

        if (_bossBarRoot != null && _bossBarRoot.activeSelf)
        {
            if (_bossRef == null || _bossRef.Dead || Time.time > _bossBarUntil)
            {
                _bossBarRoot.SetActive(false);
                _bossRef = null;
            }
            else if (_bossFill != null)
            {
                _bossFill.localScale = new Vector3(_bossRef.Health01, 1f, 1f);
            }
        }

        if (_toastGroup != null && _toastGroup.alpha > 0f)
        {
            if (Time.time >= _toastUntil)
                _toastGroup.alpha = Mathf.Max(0f, _toastGroup.alpha - Time.deltaTime * 2.5f);
            else
                _toastGroup.alpha = 1f;
        }

        PollJoystick();
    }
}
