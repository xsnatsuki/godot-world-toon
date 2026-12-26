using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// MobileUIPanels ---------------------------------------------------------------
// Menu / Help / Settings / Spell-Wheel panels for MobileUI (partial class).
// Menu, Help and Settings scroll; the wheel lays the current set out in a
// circle on touch screens (Tab on desktop). Every panel is driven by the
// same Bootstrap actions the keyboard shortcuts use, so mouse, touch and
// keys can never disagree.
public partial class MobileUI
{
    // ------------------------------------------------------------ panel scaffolding
    private GameObject CreatePanel(string name, string titleKey, Action onClose, out Transform content)
    {
        var dim = Abs(_rootRect, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            new Color(0.02f, 0.04f, 0.07f, 0.72f));
        var panel = dim.gameObject;

        var box = Abs(panel.transform, "Box", new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.92f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.04f, 0.07f, 0.11f, 0.97f));

        var title = MakeText(box, titleKey, 22, new Color(0.85f, 0.97f, 1f), TextAnchor.MiddleLeft);
        SetAbs(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-52f, -6f), new Vector2(-104f, 36f));

        MakeButton(box, "CloseBtn", "close", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -8f), new Vector2(92f, 36f),
            delegate { SoundFX.Play("click"); if (onClose != null) onClose(); }, 15);

        content = Abs(box, "Content", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -26f), new Vector2(0f, -52f), new Color(0f, 0f, 0f, 0f), false).transform;
        return panel;
    }

    private Transform MakeScrollContent(Transform parent)
    {
        var viewport = Abs(parent, "Viewport", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            new Color(0f, 0f, 0f, 0f), true);
        viewport.gameObject.AddComponent<RectMask2D>();
        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;

        var inner = Abs(viewport, "ScrollContent", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f), false);
        var layout = inner.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 8f;
        layout.padding = new RectOffset(8, 8, 8, 10);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = inner.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = inner;
        return inner;
    }

    private Text MakeSectionLabel(Transform content, string key)
    {
        var t = MakeText(content, key, 16, new Color(0.55f, 0.85f, 1f), TextAnchor.MiddleLeft);
        var le = t.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 28f;
        le.minHeight = 28f;
        return t;
    }

    private Button MakeRowButton(Transform content, string keyOrLit, Action onClick, int fontSize = 16, float height = 48f)
    {
        var btn = MakeButton(content, "RowBtn", keyOrLit, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, height), onClick, fontSize);
        var le = btn.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;
        return btn;
    }

    private Transform MakeHRow(Transform content, float height)
    {
        var go = new GameObject("HRow");
        go.transform.SetParent(content, false);
        go.AddComponent<RectTransform>();
        var layout = go.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;
        return go.transform;
    }

    private void BuildQualityButtons(Transform content)
    {
        string[] names = { "Low", "Medium", "High" };
        var texts = new Text[3];
        var row = MakeHRow(content, 48f);
        for (int i = 0; i < 3; i++)
        {
            int captured = i;
            var btn = MakeButton(row, "QualityBtn", "lit:" + names[i], new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 48f),
                delegate { if (Boot != null) Boot.ApplyQualityPreference(captured); }, 15);
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 48f;
            le.flexibleWidth = 1f;
            texts[i] = btn.GetComponentInChildren<Text>();
        }
        var capturedTexts = texts;
        _menuRefreshers.Add(delegate
        {
            if (Boot == null) return;
            for (int i = 0; i < capturedTexts.Length; i++)
                if (capturedTexts[i] != null)
                    capturedTexts[i].text = (Boot.QualityIndex == i ? "> " : "") + names[i];
        });
    }

    private Slider MakeSliderRow(Transform content, string labelKey, float min, float max, float value, Action<float> onChanged, out Text valueText)
    {
        var row = MakeHRow(content, 44f);
        var label = MakeText(row, labelKey, 16, BtnText, TextAnchor.MiddleLeft);
        var labelLe = label.gameObject.AddComponent<LayoutElement>();
        labelLe.preferredWidth = 170f;
        labelLe.flexibleWidth = 0f;

        var sgo = new GameObject("Slider");
        sgo.transform.SetParent(row, false);
        var srt = sgo.AddComponent<RectTransform>();
        srt.anchorMin = new Vector2(0.5f, 0.5f);
        srt.anchorMax = new Vector2(0.5f, 0.5f);
        var sle = sgo.AddComponent<LayoutElement>();
        sle.preferredHeight = 34f;
        sle.flexibleWidth = 1f;

        var bg = sgo.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.45f);

        var fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(sgo.transform, false);
        var fillRt = fillGo.AddComponent<RectTransform>();
        fillRt.anchorMin = new Vector2(0f, 0.25f);
        fillRt.anchorMax = new Vector2(1f, 0.75f);
        fillRt.offsetMin = new Vector2(3f, 0f);
        fillRt.offsetMax = new Vector2(-3f, 0f);
        var fillImg = fillGo.AddComponent<Image>();
        fillImg.color = new Color(0.4f, 0.8f, 1f);

        var handleGo = new GameObject("Handle");
        handleGo.transform.SetParent(sgo.transform, false);
        var handleRt = handleGo.AddComponent<RectTransform>();
        handleRt.sizeDelta = new Vector2(26f, 30f);
        var handleImg = handleGo.AddComponent<Image>();
        handleImg.color = Color.white;

        var slider = sgo.AddComponent<Slider>();
        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = value;
        slider.onValueChanged.AddListener(delegate (float v) { if (onChanged != null) onChanged(v); });

        valueText = MakeText(row, "lit:", 14, BtnText, TextAnchor.MiddleCenter);
        var vle = valueText.gameObject.AddComponent<LayoutElement>();
        vle.preferredWidth = 52f;
        vle.flexibleWidth = 0f;
        return slider;
    }

    // ------------------------------------------------------------ build all panels
    private void BuildPanels()
    {
        // ----- Menu -----
        Transform menuContent;
        _menuPanel = CreatePanel("MenuPanel", "menu", delegate { _menuPanel.SetActive(false); }, out menuContent);
        var menuScroll = MakeScrollContent(menuContent);
        BuildMenuContent(menuScroll);
        _menuPanel.SetActive(false);

        // ----- Help -----
        Transform helpContent;
        _helpPanel = CreatePanel("HelpPanel", "help", delegate { _helpPanel.SetActive(false); }, out helpContent);
        var helpScroll = MakeScrollContent(helpContent);
        var helpText = MakeText(helpScroll, "lit:", 15, new Color(0.92f, 0.97f, 1f), TextAnchor.UpperLeft);
        var helpLe = helpText.gameObject.AddComponent<LayoutElement>();
        helpLe.preferredHeight = 940f;
        helpLe.minHeight = 940f;
        _menuRefreshers.Add(delegate { if (helpText != null) helpText.text = BuildHelpText(); });
        if (helpText != null) helpText.text = BuildHelpText();
        _helpPanel.SetActive(false);

        // ----- Settings -----
        Transform settingsContent;
        _settingsPanel = CreatePanel("SettingsPanel", "settings", delegate { _settingsPanel.SetActive(false); }, out settingsContent);
        var settingsScroll = MakeScrollContent(settingsContent);
        BuildSettingsContent(settingsScroll);
        _settingsPanel.SetActive(false);

        // ----- Spell wheel -----
        Transform wheelContent;
        _wheelPanel = CreatePanel("WheelPanel", "spellwheel", delegate { _wheelPanel.SetActive(false); }, out wheelContent);
        _wheelContent = wheelContent;
        _wheelInfoText = MakeText(_wheelContent, "lit:", 16, new Color(0.9f, 0.97f, 1f), TextAnchor.MiddleCenter, true);
        SetAbs(_wheelInfoText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(260f, 110f));
        _wheelPanel.SetActive(false);
    }

    private void BuildMenuContent(Transform content)
    {
        var boot = Boot;

        MakeSectionLabel(content, "skillset");
        var setRow = MakeHRow(content, 48f);
        var setTexts = new Text[3];
        for (int i = 0; i < 3; i++)
        {
            int captured = i;
            var btn = MakeButton(setRow, "SetBtn" + i, "lit:" + L("skillset") + " " + (i + 1), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 48f),
                delegate { if (Boot != null) Boot.SetSkillSet(captured); }, 14);
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 48f;
            le.flexibleWidth = 1f;
            setTexts[i] = btn.GetComponentInChildren<Text>();
        }
        var setTextsCopy = setTexts;
        _menuRefreshers.Add(delegate
        {
            if (Boot == null) return;
            for (int i = 0; i < setTextsCopy.Length; i++)
                if (setTextsCopy[i] != null)
                    setTextsCopy[i].text = (Boot.SetIndex == i ? "> " : "") + L("skillset") + " " + (i + 1);
        });

        MakeRowButton(content, "spellwheel", delegate { ToggleWheel(); });
        var chiBtn = MakeRowButton(content, "lit:Chi", delegate { if (Boot != null) Boot.ToggleChiElement(); });
        var chiText = chiBtn.GetComponentInChildren<Text>();
        _menuRefreshers.Add(delegate
        {
            if (chiText != null && Boot != null)
                chiText.text = L("chiblastmode") + ": " + L(Boot.ChiIsIce ? "ice" : "fire");
        });
        MakeRowButton(content, "invertground", delegate { if (Boot != null) Boot.ToggleGroundInvert(); });

        MakeSectionLabel(content, "world");
        var worldTexts = new Text[WorldDef.Worlds.Length];
        for (int i = 0; i < WorldDef.Worlds.Length; i++)
        {
            int captured = i;
            var btn = MakeRowButton(content, "lit:" + WorldDef.Worlds[i].NameEn, delegate { if (Boot != null) Boot.LoadWorldByIndex(captured); });
            worldTexts[i] = btn.GetComponentInChildren<Text>();
        }
        var worldTextsCopy = worldTexts;
        _menuRefreshers.Add(delegate
        {
            if (Boot == null) return;
            for (int i = 0; i < worldTextsCopy.Length; i++)
            {
                if (worldTextsCopy[i] == null) continue;
                bool current = Boot.WorldIndex == i;
                worldTextsCopy[i].text = (current ? "> " : "") + WorldDef.Worlds[i].GetName(_lang) + "  —  " + WorldDef.Worlds[i].DescEn;
            }
        });

        var charBtn = MakeRowButton(content, "character", delegate { if (Boot != null) Boot.NextCharacter(); });
        var charText = charBtn.GetComponentInChildren<Text>();
        _menuRefreshers.Add(delegate
        {
            if (charText != null && Boot != null)
                charText.text = L("character") + ": " + CharacterDef.Characters[Boot.CharacterIndex].Name;
        });

        var restoreBtn = MakeRowButton(content, "restore", delegate { }, 16);
        var restoreTrigger = restoreBtn.gameObject.AddComponent<EventTrigger>();
        var rDown = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        rDown.callback.AddListener(delegate (BaseEventData data) { if (Boot != null) Boot.SetUIRestoreHeld(true); });
        restoreTrigger.triggers.Add(rDown);
        var rUp = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        rUp.callback.AddListener(delegate (BaseEventData data) { if (Boot != null) Boot.SetUIRestoreHeld(false); });
        restoreTrigger.triggers.Add(rUp);

        var langBtn = MakeRowButton(content, "language", delegate { if (Boot != null) Boot.CycleLanguage(); });
        var langText = langBtn.GetComponentInChildren<Text>();
        _menuRefreshers.Add(delegate
        {
            if (langText != null) langText.text = L("language") + ": " + SpellscapeLocalizer.LanguageNames[Mathf.Clamp(_lang, 0, 2)];
        });

        MakeSectionLabel(content, "quality");
        BuildQualityButtons(content);

        MakeRowButton(content, "help", delegate { ToggleHelp(); });
        MakeRowButton(content, "settings", delegate { ToggleSettings(); });
        MakeRowButton(content, "lit:Respawn", delegate { if (Boot != null && Boot.Player != null) Boot.Player.Respawn(); });
    }

    private void BuildSettingsContent(Transform content)
    {
        MakeSectionLabel(content, "camera");

        Text sensValue;
        float sensValue0 = PlayerPrefs.GetFloat("spellscape_sens", 1f);
        _sensSlider = MakeSliderRow(content, "sensitivity", 0.3f, 2.5f, sensValue0, delegate (float v)
        {
            PlayerPrefs.SetFloat("spellscape_sens", v);
            if (Boot != null && Boot.CameraRig != null) Boot.CameraRig.Sensitivity = v;
        }, out sensValue);
        _menuRefreshers.Add(delegate { if (sensValue != null && _sensSlider != null) sensValue.text = _sensSlider.value.ToString("F1"); });

        // Invert Y toggle.
        var invRow = MakeHRow(content, 44f);
        var invLabel = MakeText(invRow, "inverty", 16, BtnText, TextAnchor.MiddleLeft);
        var invLabelLe = invLabel.gameObject.AddComponent<LayoutElement>();
        invLabelLe.preferredWidth = 170f;
        invLabelLe.flexibleWidth = 0f;
        var togGo = new GameObject("InvertToggle");
        togGo.transform.SetParent(invRow, false);
        togGo.AddComponent<RectTransform>();
        var togLe = togGo.AddComponent<LayoutElement>();
        togLe.preferredWidth = 96f;
        togLe.preferredHeight = 38f;
        togLe.flexibleWidth = 0f;
        var togBg = togGo.AddComponent<Image>();
        togBg.color = new Color(0f, 0f, 0f, 0.45f);
        var togText = MakeText(togGo, "lit:OFF", 15, BtnText);
        _invertToggle = togGo.AddComponent<Toggle>();
        _invertToggle.targetGraphic = togBg;
        _invertToggle.isOn = PlayerPrefs.GetInt("spellscape_inverty", 0) != 0;
        togText.text = _invertToggle.isOn ? "ON" : "OFF";
        _invertToggle.onValueChanged.AddListener(delegate (bool v)
        {
            PlayerPrefs.SetInt("spellscape_inverty", v ? 1 : 0);
            if (Boot != null && Boot.CameraRig != null) Boot.CameraRig.InvertY = v;
            togText.text = v ? "ON" : "OFF";
        });

        Text volValue;
        float vol0 = PlayerPrefs.GetFloat("spellscape_vol", 0.8f);
        _volSlider = MakeSliderRow(content, "volume", 0f, 1f, vol0, delegate (float v)
        {
            if (SoundFX.Instance != null) SoundFX.Instance.SetVolume(v);
            else PlayerPrefs.SetFloat("spellscape_vol", v);
        }, out volValue);
        _menuRefreshers.Add(delegate { if (volValue != null && _volSlider != null) volValue.text = Mathf.RoundToInt(_volSlider.value * 100f) + "%"; });

        MakeSectionLabel(content, "quality");
        BuildQualityButtons(content);

        MakeRowButton(content, "restore", delegate { if (Boot != null) Boot.RestoreScene(); });
        MakeRowButton(content, "lit:Respawn", delegate { if (Boot != null && Boot.Player != null) Boot.Player.Respawn(); });
    }

    private string BuildHelpText()
    {
        return
            "— KEYBOARD / MOUSE —\n" +
            "WASD move · Space take off / ascend · E descend / land\n" +
            "Shift run · C blink (teleport)\n" +
            "1-5 / F select spell · left click cast (hold = charge)\n" +
            "right click cancel (hold right button + drag = camera)\n" +
            "Q Frost Nova (instant) · double-tap R also Frost Nova\n" +
            "Scroll / F1-F3 change skill set · Tab spell wheel\n" +
            "R tap: Chi Blast ice/fire · R hold: invert / rotate ground\n" +
            "T next world · U next character · hold L rebuild scene\n" +
            "H help · Esc settings · F9 language (EN/JA/ZH)\n\n" +
            "— TOUCH (Android) —\n" +
            "Left floating stick: appears where you touch, push fully to run.\n" +
            "Slide on the right half of the screen to move the camera.\n" +
            "CAST: hold to charge, release to fire. CANCEL stops a charge.\n" +
            "FLY: tap to take off, hold to ascend. LAND: hold to descend.\n" +
            "Skill bar 1-5 + F selects; SET cycles the 3 skill sets.\n" +
            "Menu (top right) holds worlds, characters, restore, language.\n\n" +
            "— THE GAME —\n" +
            "Tear a skyline open (Excalibur / fire Chi Blast cuts a CityCleft),\n" +
            "fly through the gap, then hold L to rebuild it with a keystroke.\n" +
            "Fly the Trial rings in order, slip the Waygate, meet Metras,\n" +
            "Nineteen and Helion at the plaza. Scan Shot (F) names bosses.\n" +
            "Genesis Tide rebuilds whatever you aim at.";
    }

    // ------------------------------------------------------------ open / close
    private void OpenOnly(GameObject panel)
    {
        if (_menuPanel != null) _menuPanel.SetActive(false);
        if (_helpPanel != null) _helpPanel.SetActive(false);
        if (_settingsPanel != null) _settingsPanel.SetActive(false);
        if (_wheelPanel != null) _wheelPanel.SetActive(false);
        if (panel != null) panel.SetActive(true);
        if (Boot != null && Boot.Spells != null && Boot.Spells.IsCharging) Boot.Spells.CancelCharge();
        for (int i = 0; i < _menuRefreshers.Count; i++) _menuRefreshers[i]();
    }

    public void ClosePanels()
    {
        if (_menuPanel != null) _menuPanel.SetActive(false);
        if (_helpPanel != null) _helpPanel.SetActive(false);
        if (_settingsPanel != null) _settingsPanel.SetActive(false);
        if (_wheelPanel != null) _wheelPanel.SetActive(false);
    }

    public void ToggleMenu()
    {
        if (PanelOpen(_menuPanel)) _menuPanel.SetActive(false);
        else OpenOnly(_menuPanel);
    }

    public void ToggleHelp()
    {
        if (PanelOpen(_helpPanel)) _helpPanel.SetActive(false);
        else OpenOnly(_helpPanel);
    }

    public void ToggleSettings()
    {
        if (PanelOpen(_settingsPanel)) _settingsPanel.SetActive(false);
        else
        {
            OpenOnly(_settingsPanel);
            if (_sensSlider != null && Boot != null && Boot.CameraRig != null) _sensSlider.value = Boot.CameraRig.Sensitivity;
            if (_volSlider != null && SoundFX.Instance != null) _volSlider.value = SoundFX.Instance.Volume;
            if (_invertToggle != null && Boot != null && Boot.CameraRig != null) _invertToggle.isOn = Boot.CameraRig.InvertY;
        }
    }

    public void ToggleWheel()
    {
        if (PanelOpen(_wheelPanel)) _wheelPanel.SetActive(false);
        else
        {
            OpenOnly(_wheelPanel);
            RebuildWheel();
        }
    }

    // ------------------------------------------------------------ spell wheel
    public void RebuildWheel()
    {
        if (_wheelContent == null || Boot == null) return;
        for (int i = 0; i < _wheelButtons.Count; i++)
            if (_wheelButtons[i] != null) Destroy(_wheelButtons[i]);
        _wheelButtons.Clear();

        var rect = (RectTransform)_wheelContent;
        float w = rect.rect.width, h = rect.rect.height;
        float rx = w > 60f ? Mathf.Min(w * 0.37f, 195f) : 150f;
        float ry = h > 60f ? Mathf.Min(h * 0.37f, 150f) : 110f;

        var entries = new List<SpellDef>();
        var set = Boot.CurrentSetSpells;
        if (set != null) for (int i = 0; i < set.Length; i++) entries.Add(set[i]);
        if (Boot.FrostNovaSpell != null) entries.Add(Boot.FrostNovaSpell);

        SpellDef selected = Boot.CurrentSpell;
        if (_wheelInfoText != null && selected != null)
            _wheelInfoText.text = (Boot.SelectedSlot == selected.Slot ? "> " : "") + selected.GetName(_lang) + "\n" + selected.GetDesc(_lang);

        for (int i = 0; i < entries.Count; i++)
        {
            var def = entries[i];
            int slotToSelect = def.Slot;
            float ang = (-90f + i * 360f / Mathf.Max(1, entries.Count)) * Mathf.Deg2Rad;
            var pos = new Vector2(Mathf.Cos(ang) * rx, Mathf.Sin(ang) * ry);
            string label = (Boot.SelectedSlot == slotToSelect ? "> " : "") + def.GetName(_lang);
            var capturedDef = def;
            var btn = MakeButton(_wheelContent, "WheelBtn" + i, "lit:" + label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                pos, new Vector2(122f, 46f),
                delegate
                {
                    if (Boot == null) return;
                    Boot.SelectSpellSlot(slotToSelect);
                    if (_wheelInfoText != null)
                        _wheelInfoText.text = capturedDef.GetName(_lang) + "\n" + capturedDef.GetDesc(_lang);
                    _wheelPanel.SetActive(false);
                }, 13);
            _wheelButtons.Add(btn.gameObject);
        }
    }
}
