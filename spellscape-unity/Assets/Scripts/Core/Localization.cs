using UnityEngine;

namespace Spellscape.Core
{
    // Bahasa: en / ja / zh, diganti dengan F9. Teks ditambah sesuai kebutuhan HUD.
    public enum Language { En, Ja, Zh }

    public static class Localization
    {
        public static Language Current { get; private set; } = Language.En;
        public static System.Action OnChanged;

        public static void CycleLanguage()
        {
            Current = (Language)(((int)Current + 1) % 3);
            OnChanged?.Invoke();
        }

        static readonly System.Collections.Generic.Dictionary<string, string[]> Table = new()
        {
            { "cast",     new[] { "Cast", "詠唱", "施法" } },
            { "cancel",   new[] { "Cancel", "キャンセル", "取消" } },
            { "fly",      new[] { "Fly", "飛行", "飞行" } },
            { "land",     new[] { "Land", "着陸", "降落" } },
            { "blink",    new[] { "Blink", "ブリンク", "闪现" } },
            { "restore",  new[] { "Restore", "復元", "恢复" } },
            { "world",    new[] { "World", "ワールド", "世界" } },
            { "character",new[] { "Character", "キャラ", "角色" } },
            { "skillset", new[] { "Skill Set", "スキルセット", "技能组" } },
            { "wheel",    new[] { "Spell Wheel", "スペルホイール", "法术轮" } },
            { "help",     new[] { "Help", "ヘルプ", "帮助" } },
            { "settings", new[] { "Settings", "設定", "设置" } },
        };

        public static string Get(string key)
        {
            if (Table.TryGetValue(key, out var arr)) return arr[(int)Current];
            return key;
        }
    }
}
