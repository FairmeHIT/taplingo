using System;

namespace WeChatCoach
{
    public enum TranslateDirection
    {
        None = 0,
        ToChinese = 1,
        ToEnglish = 2
    }

    /// <summary>划词翻译：方向自动判断 + 结果清理。</summary>
    public static class Translator
    {
        /// <summary>单次划词翻译的最大字符数，超过只提示、不发请求。</summary>
        public const int MaxChars = 800;

        /// <summary>
        /// 含中文 → 译成英文；否则含英文字母 → 译成中文；纯数字/符号 → None（静默忽略）。
        /// </summary>
        public static TranslateDirection Detect(string text)
        {
            if (string.IsNullOrEmpty(text)) return TranslateDirection.None;
            int cjk = 0;
            int latin = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (IsCjk(c)) cjk++;
                else if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) latin++;
            }
            if (cjk > 0) return TranslateDirection.ToEnglish;
            if (latin > 0) return TranslateDirection.ToChinese;
            return TranslateDirection.None;
        }

        public static bool IsCjk(char c)
        {
            return (c >= '\u4e00' && c <= '\u9fff')
                || (c >= '\u3400' && c <= '\u4dbf')
                || (c >= '\uf900' && c <= '\ufaff');
        }

        public static string DirectionLabel(TranslateDirection d)
        {
            if (d == TranslateDirection.ToEnglish) return "中 → 英";
            if (d == TranslateDirection.ToChinese) return "英 → 中";
            return "";
        }

        /// <summary>清理模型译文：统一换行、去首尾空白、去掉成对包裹的引号。</summary>
        public static string Normalize(string s)
        {
            if (s == null) return "";
            string t = s.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            while (t.Length >= 2)
            {
                char a = t[0];
                char b = t[t.Length - 1];
                bool quoted = (a == '"' && b == '"') || (a == '“' && b == '”') || (a == '「' && b == '」') || (a == '\'' && b == '\'');
                if (!quoted) break;
                t = t.Substring(1, t.Length - 2).Trim();
            }
            return t;
        }
    }
}