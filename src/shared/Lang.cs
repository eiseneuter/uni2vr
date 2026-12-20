// Languages: every text is written in English in the code and translated where it is shown. The tables come from src\lang (tools\mklang.py writes LangData.cs).
using System.Collections.Generic;

namespace GUVR
{
    static partial class Lang
    {
        public static readonly string[] Codes = { "en|English", "de|Deutsch", "fr|Français", "es|Español", "it|Italiano", "pt|Português (Brasil)", "pl|Polski", "ro|Română", "ru|Русский", "tr|Türkçe", "ja|日本語", "ko|한국어", "zh|简体中文", "zt|繁體中文" };
        static string code = "en"; static Dictionary<string, string> map;
        public static string Code { get { return code; } }
        public static void Use(string c)
        {
            c = string.IsNullOrEmpty(c) ? "en" : c.Trim().ToLower(); if (c == code) return; code = c; string[] t = Table(c); if (t == null) { map = null; return; }
            Dictionary<string, string> m = new Dictionary<string, string>(); for (int i = 0; i + 1 < t.Length; i += 2) m[t[i]] = t[i + 1]; map = m;
        }
        public static string T(string s) { Dictionary<string, string> m = map; string r; return s != null && m != null && m.TryGetValue(s, out r) ? r : s; }
        public static string F(string s, params object[] a) { return string.Format(T(s), a); }
        // Segoe UI has no Chinese, Japanese or Korean
        public static string Font { get { switch (code) { case "ja": return "Yu Gothic UI"; case "ko": return "Malgun Gothic"; case "zh": return "Microsoft YaHei UI"; case "zt": return "Microsoft JhengHei UI"; } return "Segoe UI"; } }
    }
}
