using UnityEngine;
using UnityEngine.UI;

// LoadingScreen ----------------------------------------------------------------
// Staged loading overlay shown while SpellscapeBootstrap boots the game.
// The bar is divided into stage ranges (data 0-25%, shaders 25-85%, world
// 85-100%) and inside each stage the percent only moves when real work
// units complete: data steps done, materials warmed, world sub-steps.
// No fake creeping bar — the number is always work-done / work-total.
public class LoadingScreen : MonoBehaviour
{
    private int _lang;
    private Text _stageText;
    private Text _countText;
    private Text _pctText;
    private Image _fill;

    private void Awake()
    {
        if (PlayerPrefs.HasKey("spellscape_lang"))
        {
            _lang = PlayerPrefs.GetInt("spellscape_lang", 0);
        }
        else if (Application.systemLanguage == SystemLanguage.Japanese) _lang = 1;
        else if (Application.systemLanguage == SystemLanguage.Chinese
                 || Application.systemLanguage == SystemLanguage.ChineseSimplified
                 || Application.systemLanguage == SystemLanguage.ChineseTraditional) _lang = 2;
        else _lang = 0;
        BuildUi();
    }

    /// Stage 0 = update check (0-10%), 1 = data (10-30%), 2 = shaders
    /// (30-85%), 3 = world (85-100%). done/total are real completed units.
    public void SetProgress(int stage, int done, int total, string labelKeyOverride = null)
    {
        float frac = total > 0 ? Mathf.Clamp01((float)done / total) : 1f;
        SetStageFraction(stage, frac, labelKeyOverride, done, total);
    }

    public void SetStageFraction(int stage, float frac, string labelKeyOverride = null)
    {
        SetStageFraction(stage, frac, labelKeyOverride, 0, 0);
    }

    private void SetStageFraction(int stage, float frac, string labelKeyOverride, int done, int total)
    {
        frac = Mathf.Clamp01(frac);
        float pct;
        string key;
        if (stage <= 0) { pct = frac * 10f; key = "load_update_check"; }
        else if (stage == 1) { pct = 10f + frac * 20f; key = "load_data"; }
        else if (stage == 2) { pct = 30f + frac * 55f; key = "load_shaders"; }
        else { pct = 85f + frac * 15f; key = "load_world"; }
        if (!string.IsNullOrEmpty(labelKeyOverride)) key = labelKeyOverride;
        Apply(pct, key, done, total);
    }

    public void Complete()
    {
        Apply(100f, "load_done", 0, 0);
    }

    public void Dismiss()
    {
        Destroy(gameObject);
    }

    private void Apply(float pct, string key, int done, int total)
    {
        if (_fill != null)
        {
            var rt = _fill.rectTransform;
            rt.anchorMax = new Vector2(Mathf.Clamp01(pct / 100f), 1f);
        }
        if (_pctText != null) _pctText.text = Mathf.RoundToInt(pct) + "%";
        if (_stageText != null) _stageText.text = SpellscapeLocalizer.Get(key, _lang);
        if (_countText != null) _countText.text = total > 0 ? (done + " / " + total) : "";
    }

    private void BuildUi()
    {
        var go = new GameObject("LoadingCanvas");
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var bg = new GameObject("Bg");
        bg.transform.SetParent(go.transform, false);
        var bgImg = bg.AddComponent<Image>();
        bgImg.color = new Color(0.02f, 0.04f, 0.08f, 1f);
        var bgRt = bgImg.rectTransform;
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;

        var font = ProceduralFactory.FontFor(_lang);

        var title = MakeText(go.transform, "SPELLScape", 46, new Color(0.82f, 0.94f, 1f), font);
        Center(title.rectTransform, new Vector2(0f, 120f), new Vector2(640f, 64f));

        var barBg = new GameObject("BarBg");
        barBg.transform.SetParent(go.transform, false);
        var barImg = barBg.AddComponent<Image>();
        barImg.color = new Color(0f, 0f, 0f, 0.55f);
        Center(barImg.rectTransform, new Vector2(0f, 30f), new Vector2(520f, 18f));

        var fillGo = new GameObject("BarFill");
        fillGo.transform.SetParent(barBg.transform, false);
        _fill = fillGo.AddComponent<Image>();
        _fill.color = new Color(0.45f, 0.8f, 1f);
        var frt = _fill.rectTransform;
        frt.anchorMin = new Vector2(0f, 0f);
        frt.anchorMax = new Vector2(0f, 1f);
        frt.offsetMin = new Vector2(2f, 2f);
        frt.offsetMax = new Vector2(-2f, -2f);

        _pctText = MakeText(go.transform, "0%", 32, new Color(0.9f, 0.97f, 1f), font);
        Center(_pctText.rectTransform, new Vector2(0f, -18f), new Vector2(300f, 44f));

        _stageText = MakeText(go.transform, SpellscapeLocalizer.Get("load_data", _lang), 20, new Color(0.75f, 0.9f, 1f), font);
        Center(_stageText.rectTransform, new Vector2(0f, -56f), new Vector2(520f, 30f));

        _countText = MakeText(go.transform, "", 16, new Color(0.6f, 0.8f, 0.95f), font);
        Center(_countText.rectTransform, new Vector2(0f, -84f), new Vector2(300f, 24f));
    }

    private static void Center(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static Text MakeText(Transform parent, string contents, int size, Color color, Font font)
    {
        var go = new GameObject("Txt");
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.text = contents;
        return t;
    }
}
