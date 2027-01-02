using System.Collections.Generic;
using UnityEngine;

// SpellscapeData ---------------------------------------------------------------
// Canonical spell / world / character tables and the en/ja/zh localisation,
// transcribed from the original game's specification:
//   "Tear a skyline open, fly through the gap, then rebuild it with a
//    keystroke in this five-world spell sandbox."
// Skill bar (Set 1): Attack, 1 Chi Blast, 2 Shuriken, 3 Crimson Eye,
//                    4 Excalibur, 5 Bloom Arc, F Scan Shot, Frost Nova (Q).
// Sets 2 and 3 keep the same layout (Attack / 1-5 / F) with alternate spells
// so Scroll / F1-F3 / the mobile SET button always have somewhere to go.
public enum SpellKind
{
    Bolt, Orb, ShurikenFan, PierceBeam, SwordWave, BloomArc, Scan,
    FrostNova, Starfall, GaleStep, GenesisTide, Waygate, EarthInvert
}

public class SpellDef
{
    public string Id;
    public int Slot;              // 0 = Attack, 1-5 = number keys, 6 = F key, 9 = Q quick slot
    public SpellKind Kind;
    public string NameEn, NameJa, NameZh, ShortName;
    public string DescEn, DescJa, DescZh;
    public Color Color;
    public float Mana, Cooldown, Speed, Damage, Radius, Life;
    public int Element;           // 0 = spell element, 1 = ice, 2 = fire (Chi Blast toggles at runtime)
    public bool Pierce;           // flies through bosses (Crimson Eye / Storm Lance)
    public bool Cleft;            // can tear a CityCleft through buildings
    public bool HealsPlayer;
    public float HealAmount;
    public float ScanRadius;

    public string GetName(int lang)
    {
        string s = lang == 1 ? NameJa : (lang == 2 ? NameZh : NameEn);
        return string.IsNullOrEmpty(s) ? NameEn : s;
    }

    public string GetDesc(int lang)
    {
        string s = lang == 1 ? DescJa : (lang == 2 ? DescZh : DescEn);
        return string.IsNullOrEmpty(s) ? DescEn : s;
    }

    private static SpellDef Make(string id, int slot, SpellKind kind, string en, string ja, string zh, string shortName,
        Color color, float mana, float cooldown, float speed, float damage, float radius, float life,
        string descEn, string descJa = null, string descZh = null,
        int element = 0, bool pierce = false, bool cleft = false, bool heals = false, float heal = 0f, float scanRadius = 0f)
    {
        return new SpellDef
        {
            Id = id, Slot = slot, Kind = kind, NameEn = en, NameJa = ja, NameZh = zh, ShortName = shortName,
            Color = color, Mana = mana, Cooldown = cooldown, Speed = speed, Damage = damage, Radius = radius, Life = life,
            DescEn = descEn, DescJa = descJa, DescZh = descZh, Element = element, Pierce = pierce, Cleft = cleft,
            HealsPlayer = heals, HealAmount = heal, ScanRadius = scanRadius
        };
    }

    public static SpellDef Attack()
    {
        return Make("attack", 0, SpellKind.Bolt, "Attack", "攻撃", "攻击", "ATK",
            new Color(1f, 0.9f, 0.55f), 2f, 0.18f, 40f, 12f, 0.35f, 1.6f,
            "Fast basic bolt (left click / CAST).");
    }

    public static SpellDef FrostNova()
    {
        return Make("frost_nova", 9, SpellKind.FrostNova, "Frost Nova", "氷結新星", "霜冻新星", "FROST",
            new Color(0.55f, 0.85f, 1f), 18f, 1.6f, 0f, 30f, 9f, 0f,
            "Q (or double-tap R): freezing ring around you. Slows bosses, freezes rubble.",
            "Qキー（またはRダブルタップ）: 周囲を氷結させる。ボスを遅くする。", "Q键（或双击R）：冻结你周围的环。减速Boss。", heals: false);
    }

    // Index 0..6 = [Attack, 1, 2, 3, 4, 5, F]
    public static SpellDef[][] BuildSets()
    {
        var set1 = new[]
        {
            Attack(),
            Make("chi_blast", 1, SpellKind.Orb, "Chi Blast", "気弾", "气弹", "CHI",
                new Color(0.5f, 0.9f, 1f), 10f, 0.55f, 27f, 34f, 0.8f, 3f,
                "Heavy orb. R toggles Ice/Fire. Fire tears buildings open (CityCleft).",
                "重い気弾。Rで氷/炎切替。炎は建物を割り開く。", "重气弹。R切换冰/火。火焰会撕裂建筑。", cleft: true),
            Make("shuriken", 2, SpellKind.ShurikenFan, "Shuriken", "手裏剣", "手里剑", "SHU",
                new Color(0.85f, 0.9f, 1f), 8f, 0.38f, 50f, 14f, 0.3f, 1.8f,
                "Triple spinning blades. Fast and cheap."),
            Make("crimson_eye", 3, SpellKind.PierceBeam, "Crimson Eye", "紅の目", "红眼", "EYE",
                new Color(1f, 0.2f, 0.3f), 14f, 0.8f, 72f, 42f, 0.4f, 1.4f,
                "Piercing lance. Bonus damage to bosses; reveals their name.",
                "貫通する槍。ボスにボーナスダメージ。", "穿透长枪。对Boss额外伤害。", pierce: true),
            Make("excalibur", 4, SpellKind.SwordWave, "Excalibur", "エクスカリバー", "圣剑", "EXC",
                new Color(1f, 0.85f, 0.35f), 24f, 1.4f, 31f, 72f, 1.2f, 2.2f,
                "Giant sword wave. Cuts a CityCleft clean through a building — fly the gap!",
                "巨大な剣波。建物を裂け目ごと切り開く。隙間を飛び抜けよう！", "巨剑波。把建筑切开裂口——飞过去！", cleft: true),
            Make("bloom_arc", 5, SpellKind.BloomArc, "Bloom Arc", "開花アーク", "绽放弧", "BLM",
                new Color(0.55f, 1f, 0.65f), 16f, 0.9f, 25f, 26f, 0.9f, 2.6f,
                "Blooming arc of petals. Damages enemies, mends your HP.",
                "花びらの弧。敵にダメージ、自分を回復。", "花瓣弧。伤害敌人并回复自己。", heals: true, heal: 12f),
            Make("scan_shot", 6, SpellKind.Scan, "Scan Shot", "スキャンショット", "扫描射击", "SCAN",
                new Color(0.4f, 1f, 0.9f), 4f, 0.6f, 0f, 0f, 0f, 0f,
                "Instant ping: identifies bosses and how hurt a structure is.",
                "即時スキャン: ボスと建物の状態を表示。", "即时扫描：显示Boss与建筑状态。", scanRadius: 40f),
        };

        var set2 = new[]
        {
            Attack(),
            Make("flame_wave", 1, SpellKind.Orb, "Flame Wave", "火炎波", "火焰波", "FLM",
                new Color(1f, 0.45f, 0.15f), 12f, 0.6f, 26f, 40f, 1f, 2.6f,
                "Rolling flame orb. Big splash, tears buildings open.", element: 2, cleft: true),
            Make("gale_fan", 2, SpellKind.ShurikenFan, "Gale Fan", "疾風扇", "疾风扇", "GALE",
                new Color(0.4f, 1f, 0.85f), 8f, 0.3f, 56f, 13f, 0.3f, 1.6f,
                "A fan of wind blades. Very fast refire."),
            Make("stone_spike", 3, SpellKind.Orb, "Stone Spike", "石突", "石刺", "STN",
                new Color(0.75f, 0.62f, 0.45f), 14f, 0.8f, 23f, 48f, 0.9f, 2.6f,
                "A jagged boulder that smashes rubble loose.", cleft: true),
            Make("starfall", 4, SpellKind.Starfall, "Starfall", "星落", "星坠", "STR",
                new Color(1f, 0.95f, 0.6f), 20f, 1.2f, 30f, 56f, 1.1f, 3f,
                "Calls a star down on the aimed point."),
            Make("bloom_bow", 5, SpellKind.BloomArc, "Bloom Bow", "開花弓", "绽放弓", "BOW",
                new Color(0.7f, 1f, 0.8f), 14f, 0.8f, 25f, 10f, 0.9f, 2.6f,
                "Mostly healing: restores a lot of HP, lightly stings bosses.", heals: true, heal: 30f),
            Make("pulse_scan", 6, SpellKind.Scan, "Pulse Scan", "パルススキャン", "脉冲扫描", "PLS",
                new Color(0.4f, 0.9f, 1f), 6f, 0.7f, 0f, 0f, 0f, 0f,
                "Wide ping that pings every boss in range.", scanRadius: 70f),
        };

        var set3 = new[]
        {
            Attack(),
            Make("genesis_tide", 1, SpellKind.GenesisTide, "Genesis Tide", "創世の潮", "创世潮汐", "GEN",
                new Color(0.35f, 0.8f, 1f), 22f, 1.5f, 0f, 0f, 15f, 0f,
                "The tide of rebuilding: restores structures around the aimed point.",
                "再構築の潮: 狙った地点周辺の建物を復旧する。", "重构之潮：恢复瞄准点周围的建筑。"),
            Make("waygate", 2, SpellKind.Waygate, "Waygate", "界門", "界门", "WAY",
                new Color(0.6f, 0.6f, 1f), 12f, 1f, 0f, 0f, 0f, 0f,
                "Step forward through a gate of light (a long blink)."),
            Make("storm_lance", 3, SpellKind.PierceBeam, "Storm Lance", "雷槍", "雷枪", "STM",
                new Color(0.7f, 0.8f, 1f), 16f, 0.7f, 82f, 48f, 0.4f, 1.4f,
                "A piercing lance of storm-light.", pierce: true),
            Make("earth_invert", 4, SpellKind.EarthInvert, "Earth Invert", "地反転", "地倾倒", "INV",
                new Color(0.8f, 0.65f, 0.4f), 10f, 2f, 0f, 0f, 0f, 0f,
                "Flips the ground over (also: hold R). The world turns under you."),
            Make("sky_cleft", 5, SpellKind.SwordWave, "Sky Cleft", "空の裂け目", "天空裂口", "SKY",
                new Color(0.75f, 0.7f, 1f), 30f, 1.8f, 33f, 95f, 1.5f, 2.4f,
                "Tears the skyline open harder than Excalibur.", cleft: true),
            Make("deep_scan", 6, SpellKind.Scan, "Deep Scan", "深スキャン", "深度扫描", "DEEP",
                new Color(0.5f, 1f, 0.75f), 6f, 0.7f, 0f, 0f, 0f, 0f,
                "Deepest ping: reveals every boss in a huge radius.", scanRadius: 100f),
        };

        return new[] { set1, set2, set3 };
    }
}

public class WorldDef
{
    public int Index;
    public string NameEn, NameJa, NameZh, DescEn;
    public Color Sky, Fog, Ground, Accent, BuildingTint, SunColor;
    public float FogStart, FogEnd, SunIntensity;
    public bool IsCity, IsRing, IsNight, HasSea;

    public string GetName(int lang)
    {
        string s = lang == 1 ? NameJa : (lang == 2 ? NameZh : NameEn);
        return string.IsNullOrEmpty(s) ? NameEn : s;
    }

    private static WorldDef Make(int i, string en, string ja, string zh, string desc,
        Color sky, Color fog, float fogStart, float fogEnd, Color ground, Color accent, Color buildings,
        float sunI, Color sun, bool city = false, bool ring = false, bool night = false, bool sea = false)
    {
        return new WorldDef
        {
            Index = i, NameEn = en, NameJa = ja, NameZh = zh, DescEn = desc,
            Sky = sky, Fog = fog, FogStart = fogStart, FogEnd = fogEnd, Ground = ground,
            Accent = accent, BuildingTint = buildings, SunIntensity = sunI, SunColor = sun,
            IsCity = city, IsRing = ring, IsNight = night, HasSea = sea
        };
    }

    // The menu shows seven names (as in the original); all seven are playable here.
    public static readonly WorldDef[] Worlds =
    {
        Make(0, "Seaside City", "海辺の都市", "海滨城市", "A skyline by the sea. Tear it, fly the gap, rebuild it.",
            new Color(0.35f, 0.65f, 0.95f), new Color(0.62f, 0.78f, 0.92f), 70f, 240f,
            new Color(0.42f, 0.62f, 0.38f), new Color(0.2f, 0.55f, 0.9f), new Color(0.85f, 0.88f, 0.95f),
            1.15f, new Color(1f, 0.96f, 0.84f), city: true, sea: true),
        Make(1, "Ring World", "リングワールド", "环世界", "Inside an O'Neill cylinder: the ground curves up to meet the sky.",
            new Color(0.25f, 0.5f, 0.85f), new Color(0.5f, 0.68f, 0.9f), 120f, 520f,
            new Color(0.45f, 0.66f, 0.42f), new Color(0.9f, 0.75f, 0.3f), new Color(0.8f, 0.85f, 0.92f),
            1.1f, new Color(1f, 0.97f, 0.88f), city: true, ring: true),
        Make(2, "Mars", "火星", "火星", "Red dust, habitat domes and a hot StormWall on the horizon.",
            new Color(0.85f, 0.5f, 0.3f), new Color(0.9f, 0.62f, 0.42f), 45f, 180f,
            new Color(0.72f, 0.38f, 0.22f), new Color(0.95f, 0.55f, 0.25f), new Color(0.9f, 0.85f, 0.8f),
            1.2f, new Color(1f, 0.85f, 0.65f)),
        Make(3, "Greyhaven", "灰港", "灰港", "A grey harbour city under permanent harbour-fog.",
            new Color(0.45f, 0.52f, 0.62f), new Color(0.55f, 0.6f, 0.68f), 35f, 150f,
            new Color(0.4f, 0.44f, 0.48f), new Color(0.5f, 0.6f, 0.75f), new Color(0.55f, 0.6f, 0.68f),
            0.75f, new Color(0.9f, 0.93f, 1f), city: true),
        Make(4, "The Vale", "渓谷", "谷地", "A green vale drowned in the GrassSea. Quiet, soft and endless.",
            new Color(0.45f, 0.75f, 0.9f), new Color(0.7f, 0.85f, 0.9f), 60f, 220f,
            new Color(0.38f, 0.68f, 0.34f), new Color(0.5f, 0.95f, 0.55f), new Color(0.85f, 0.88f, 0.8f),
            1.1f, new Color(1f, 0.98f, 0.88f)),
        Make(5, "Night Stones", "夜の石群", "夜石", "Standing stones under a risen moon. Crystals glow after dark.",
            new Color(0.04f, 0.07f, 0.18f), new Color(0.08f, 0.11f, 0.24f), 40f, 170f,
            new Color(0.2f, 0.23f, 0.3f), new Color(0.45f, 0.85f, 1f), new Color(0.5f, 0.55f, 0.7f),
            0.35f, new Color(0.7f, 0.8f, 1f), night: true),
        Make(6, "Aureole", "アウレオレ", "金晕", "A golden sky-isle ringed by light. Mind the edge of the world.",
            new Color(0.98f, 0.8f, 0.45f), new Color(0.98f, 0.85f, 0.6f), 70f, 260f,
            new Color(0.85f, 0.78f, 0.58f), new Color(1f, 0.8f, 0.3f), new Color(0.95f, 0.9f, 0.75f),
            1.25f, new Color(1f, 0.92f, 0.7f)),
    };
}

public class CharacterDef
{
    public string Name;
    public Color Body, Hair, Accent, Skin;
    public float Scale;

    public static readonly CharacterDef[] Characters =
    {
        new CharacterDef { Name = "Mio",     Body = new Color(0.88f, 0.9f, 0.95f), Hair = new Color(0.58f, 0.52f, 0.88f), Accent = new Color(0.95f, 0.75f, 0.35f),   Skin = new Color(0.98f, 0.85f, 0.72f), Scale = 1f },
        new CharacterDef { Name = "Rin",     Body = new Color(0.85f, 0.25f, 0.35f), Hair = new Color(0.55f, 0.15f, 0.2f), Accent = new Color(1f, 0.75f, 0.4f),  Skin = new Color(0.98f, 0.86f, 0.74f), Scale = 0.96f },
        new CharacterDef { Name = "Sora",    Body = new Color(0.2f, 0.75f, 0.65f),  Hair = new Color(0.95f, 0.8f, 0.35f), Accent = new Color(0.95f, 0.95f, 0.6f), Skin = new Color(0.96f, 0.82f, 0.68f), Scale = 1.05f },
    };
}

/// en / ja / zh UI strings. Keys are resolved by SpellscapeLocalizer.Get.
public static class SpellscapeLocalizer
{
    public static readonly string[] LanguageNames = { "English", "日本語", "中文" };

    private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
    {
        { "menu",          new[] { "MENU", "メニュー", "菜单" } },
        { "help",          new[] { "HELP", "ヘルプ", "帮助" } },
        { "settings",      new[] { "SETTINGS", "設定", "设置" } },
        { "close",         new[] { "Close", "閉じる", "关闭" } },
        { "cast",          new[] { "CAST", "キャスト", "施放" } },
        { "cancel",        new[] { "CANCEL", "キャンセル", "取消" } },
        { "fly",           new[] { "FLY", "飛行", "飞行" } },
        { "land",          new[] { "LAND", "着陸", "降落" } },
        { "descend",       new[] { "DESCEND", "降下", "下降" } },
        { "blink",         new[] { "BLINK", "瞬間移動", "闪现" } },
        { "frost",         new[] { "FROST", "氷結新星", "霜冻新星" } },
        { "world",         new[] { "World", "世界", "世界" } },
        { "character",     new[] { "Character", "キャラクター", "角色" } },
        { "restore",       new[] { "Restore Scene (hold L)", "シーン復旧（L長押し）", "恢复场景（长按L）" } },
        { "spellwheel",    new[] { "Spell Wheel (Tab)", "スペルウィール（Tab）", "法术轮盘（Tab）" } },
        { "skillset",      new[] { "Skill Set", "スキルセット", "技能组" } },
        { "language",      new[] { "Language (F9)", "言語（F9）", "语言（F9）" } },
        { "quality",       new[] { "Quality", "画質", "画质" } },
        { "invertground",  new[] { "Invert / Rotate Ground (hold R)", "地反転・回転（R長押し）", "翻转地面（长按R）" } },
        { "chiblastmode",  new[] { "Chi Blast Element (R)", "気弾の属性（R）", "气弹属性（R）" } },
        { "camera",        new[] { "Camera", "カメラ", "相机" } },
        { "sensitivity",   new[] { "Sensitivity", "感度", "灵敏度" } },
        { "inverty",       new[] { "Invert Y", "Y反転", "Y轴反转" } },
        { "volume",        new[] { "Volume", "音量", "音量" } },
        { "back",          new[] { "Back", "戻る", "返回" } },
        { "selected",      new[] { "Selected", "選択中", "已选择" } },
        { "tapaspell",     new[] { "Tap a spell to select it", "スペルをタップして選択", "点选法术" } },
        { "holdl",         new[] { "Hold L (or the Restore button) to rebuild the world…", "L長押しで世界を再構築…", "长按L重建世界…" } },
        { "trialnext",     new[] { "Trial ring! {0}/{1}", "トライアルリング！ {0}/{1}", "试炼之环！ {0}/{1}" } },
        { "trialdone",     new[] { "Trials complete! HP/MP restored.", "トライアル完了！HP/MP回復。", "试炼完成！HP/MP已恢复。" } },
        { "bossdefeated",  new[] { "{0} defeated! Hold L to restore the scene.", "{0}を倒した！L長押しでシーン復旧。", "击败了{0}！长按L恢复场景。" } },
        { "scannedboss",   new[] { "Scanned: {0} — HP {1}%", "スキャン: {0} — HP {1}%", "已扫描：{0} — HP {1}%" } },
        { "scannedstruct", new[] { "Structure scanned — integrity {0}%", "構造スキャン — 健全度 {0}%", "已扫描建筑 — 完整度 {0}%" } },
        { "nothingthere",  new[] { "Scan: nothing in range.", "スキャン: 範囲内に無し。", "扫描：范围内无目标。" } },
        { "frostcast",     new[] { "Frost Nova!", "氷結新星！", "霜冻新星！" } },
        { "cancelled",     new[] { "Cast cancelled.", "キャンセルしました。", "已取消施放。" } },
        { "nomana",        new[] { "Not enough mana!", "マナ不足！", "法力不足！" } },
        { "oncooldown",    new[] { "Not ready yet…", "まだ準備中…", "冷却中…" } },
        { "respawned",     new[] { "You fell — back at the plaza.", "落ちた — 広場に戻る。", "你掉落了——回到广场。" } },
        { "welcome",       new[] { "Spellscape — tear the skyline open, fly the gap, rebuild it with a keystroke.", "Spellscape — 街を裂き、隙間を飛び、キーひと押しで再構築。", "Spellscape — 撕开天际线，飞过裂口，一键重建。" } },
        { "ice",           new[] { "Ice", "氷", "冰" } },
        { "fire",          new[] { "Fire", "炎", "火" } },
        { "groundinverted", new[] { "The ground turns over!", "地面が反転した！", "地面翻转了！" } },
        { "groundnormal",  new[] { "The ground settles back.", "地面が戻った。", "地面恢复原样。" } },
        { "restored",      new[] { "Scene restored.", "シーンを復旧しました。", "场景已恢复。" } },
        { "genesis",       new[] { "Genesis Tide rebuilds the shore…", "創世の潮が岸を再構築…", "创世之潮重建岸边…" } },
        { "load_data",     new[] { "Loading data…", "データを読み込み中…", "正在载入数据…" } },
        { "load_shaders",  new[] { "Compiling shaders", "シェーダーをコンパイル中", "正在编译着色器" } },
        { "load_world",    new[] { "Preparing world", "ワールドを準備中", "正在准备世界" } },
        { "load_world_sky", new[] { "Setting sky & light", "空と光を設定中", "设置天空与光照" } },
        { "load_world_theme", new[] { "Building terrain", "地形を構築中", "正在构建地形" } },
        { "load_world_landmarks", new[] { "Placing landmarks & bosses", "ランドマークとボスを配置中", "正在放置地标与首领" } },
        { "load_world_finish", new[] { "Finalizing spawn", "スポーン地点を確定中", "正在确定出生点" } },
        { "load_done",     new[] { "Ready!", "準備完了！", "准备完成！" } },
        { "load_update_check", new[] { "Checking for updates…", "アップデートを確認中…", "正在检查更新…" } },
        { "load_update_downloading", new[] { "Downloading update…", "アップデートをダウンロード中…", "正在下载更新…" } },
        { "load_update_current", new[] { "Up to date", "最新です", "已是最新版本" } },
        { "load_update_done", new[] { "Update installed", "アップデート適用済み", "更新安装完成" } },
        { "load_update_offline", new[] { "Offline — playing local version", "オフライン — ローカル版を起動", "离线 — 运行本地版本" } },
        { "load_update_needsapk", new[] { "Update available — please install the new app version", "アップデートあり — 新しいアプリ版を取得してください", "有可用更新 — 请安装新版本应用" } },
        { "updatedto",     new[] { "Updated to v{0}!", "v{0} に更新しました！", "已更新到 v{0}！" } },
    };

    public static string Get(string key, int lang)
    {
        string[] arr;
        if (Table.TryGetValue(key, out arr))
        {
            int i = Mathf.Clamp(lang, 0, 2);
            return arr[i];
        }
        return key;
    }
}
