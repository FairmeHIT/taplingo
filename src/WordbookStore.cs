using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace WeChatCoach
{
    public class WordEntry
    {
        public string wrong { get; set; }
        public string correct { get; set; }
        public int count { get; set; }
        public string type { get; set; }
        public string note_zh { get; set; }
        public string example { get; set; }
        public string first_seen { get; set; }
        public string last_seen { get; set; }
    }

    /// <summary>
    /// 单词本：从纠错 edits 中提取“单词级”错误（如 recieve→receive、teh→the、alot→a lot、
    /// input done→type done 里的 input→type），按 错误→正确 去重累计，存 wordbook.jsonl（整文件重写，体积小）。
    /// </summary>
    public static class WordbookStore
    {
        private static readonly object _lock = new object();
        private static readonly JavaScriptSerializer Ser = new JavaScriptSerializer();

        /// <summary>单个英文单词：只含 ASCII 字母、撇号或连字符，至少一个字母，长度 1..30。</summary>
        public static bool IsWordToken(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 30) return false;
            bool hasLetter = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) hasLetter = true;
                else if (c == '\'' || c == '-' || c == '\u2019') { }
                else return false;
            }
            return hasLetter;
        }

        /// <summary>替换结果：1~2 个英文单词（如 a lot、ice cream），长度 <= 40。</summary>
        public static bool IsShortPhrase(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 40) return false;
            string[] parts = s.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 1 || parts.Length > 2) return false;
            for (int i = 0; i < parts.Length; i++)
            {
                if (!IsWordToken(parts[i])) return false;
            }
            return true;
        }

        private static string TrimPunct(string s)
        {
            if (s == null) return "";
            string p = ".,!?;:\"\u201c\u201d()[]";
            int a = 0, b = s.Length - 1;
            while (a <= b && p.IndexOf(s[a]) >= 0) a++;
            while (b >= a && p.IndexOf(s[b]) >= 0) b--;
            if (a > b) return "";
            return s.Substring(a, b - a + 1);
        }

        private static string Key(string wrong, string correct)
        {
            return (wrong ?? "").Trim().ToLowerInvariant() + "\u0001" + (correct ?? "").Trim().ToLowerInvariant();
        }

        private static WordEntry Make(string wrong, string correct, EditItem ed, string original, string ts)
        {
            WordEntry w = new WordEntry();
            w.wrong = wrong;
            w.correct = correct;
            w.type = string.IsNullOrEmpty(ed.type) ? "拼写" : ed.type;
            w.note_zh = ed.explain_zh ?? "";
            w.example = Clip((original ?? "").Trim().Replace("\r", " ").Replace("\n", " "), 200);
            w.count = 1;
            w.first_seen = ts;
            w.last_seen = ts;
            return w;
        }

        /// <summary>
        /// 尝试把一个 edit 拆成若干“单词级”条目；不是单词级错误返回空列表。
        /// 规则 A：before 是单个单词、after 是 1~2 个单词（recieve→receive、teh→the、alot→a lot）。
        /// 规则 B：before/after 是 2~3 个单词且词数相同，只取发生变化的词对（input done→type done 得 input→type）；
        ///         只有 1 处变化时必收，多处变化仅在 type 为“拼写”时逐对收（避免语序调整产生的噪声）；
        ///         只改大小写的差异不计。
        /// </summary>
        public static List<WordEntry> TryExtractAll(EditItem ed, string original, string ts)
        {
            List<WordEntry> res = new List<WordEntry>();
            if (ed == null) return res;
            string b = (ed.before ?? "").Trim();
            string a = (ed.after ?? "").Trim();
            if (b.Length == 0 || a.Length == 0) return res;
            string[] bt = b.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string[] at = a.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (bt.Length == 1)
            {
                if (at.Length <= 2)
                {
                    string wb = TrimPunct(bt[0]);
                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i < at.Length; i++)
                    {
                        if (i > 0) sb.Append(' ');
                        sb.Append(TrimPunct(at[i]));
                    }
                    string wa = sb.ToString();
                    if (IsWordToken(wb) && IsShortPhrase(wa) && !string.Equals(wb, wa, StringComparison.OrdinalIgnoreCase))
                        res.Add(Make(wb, wa, ed, original, ts));
                }
                return res;
            }
            if (bt.Length >= 2 && bt.Length <= 3 && at.Length == bt.Length)
            {
                List<int> diffs = new List<int>();
                bool allWords = true;
                for (int i = 0; i < bt.Length; i++)
                {
                    string x = TrimPunct(bt[i]);
                    string y = TrimPunct(at[i]);
                    if (string.Equals(x, y, StringComparison.OrdinalIgnoreCase)) continue;
                    diffs.Add(i);
                    if (!IsWordToken(x) || !IsWordToken(y)) allWords = false;
                }
                if (!allWords || diffs.Count == 0) return res;
                bool spelling = string.Equals(ed.type, "拼写", StringComparison.Ordinal);
                if (diffs.Count == 1 || spelling)
                {
                    for (int k = 0; k < diffs.Count; k++)
                    {
                        int i = diffs[k];
                        res.Add(Make(TrimPunct(bt[i]), TrimPunct(at[i]), ed, original, ts));
                    }
                }
            }
            return res;
        }

        /// <summary>把一条纠错里的单词级错误合并进 map/order；新增或更新的条目加入 touched（同一句里重复的只记一次）。</summary>
        private static void MergeInto(Dictionary<string, WordEntry> map, List<WordEntry> order, string original, List<EditItem> edits, string ts, List<WordEntry> touched)
        {
            if (edits == null || edits.Count == 0) return;
            HashSet<string> seenInCall = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (EditItem ed in edits)
            {
                List<WordEntry> cands = TryExtractAll(ed, original, ts);
                for (int j = 0; j < cands.Count; j++)
                {
                    WordEntry cand = cands[j];
                    string k = Key(cand.wrong, cand.correct);
                    if (!seenInCall.Add(k)) continue;
                    WordEntry cur;
                    if (map.TryGetValue(k, out cur))
                    {
                        cur.count = cur.count + 1;
                        cur.last_seen = ts;
                        if (string.IsNullOrEmpty(cur.note_zh) && !string.IsNullOrEmpty(cand.note_zh)) cur.note_zh = cand.note_zh;
                        if (string.IsNullOrEmpty(cur.type)) cur.type = cand.type;
                        if (string.IsNullOrEmpty(cur.example)) cur.example = cand.example;
                        if (touched != null) touched.Add(cur);
                    }
                    else
                    {
                        map[k] = cand;
                        order.Add(cand);
                        if (touched != null) touched.Add(cand);
                    }
                }
            }
        }

        private static Dictionary<string, WordEntry> BuildMap(List<WordEntry> all)
        {
            Dictionary<string, WordEntry> map = new Dictionary<string, WordEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (WordEntry w in all)
            {
                string k = Key(w.wrong, w.correct);
                if (!map.ContainsKey(k)) map[k] = w;
            }
            return map;
        }

        /// <summary>把一条纠错里的单词级错误记入单词本；返回本次新增或更新的条目（同一句里重复的只记一次）。</summary>
        public static List<WordEntry> AddFromEdits(string original, List<EditItem> edits, string ts)
        {
            List<WordEntry> touched = new List<WordEntry>();
            if (edits == null || edits.Count == 0) return touched;
            try
            {
                lock (_lock)
                {
                    List<WordEntry> all = LoadAllUnlocked();
                    Dictionary<string, WordEntry> map = BuildMap(all);
                    MergeInto(map, all, original, edits, ts, touched);
                    if (touched.Count > 0) SaveAllUnlocked(all);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("wordbook add failed", ex);
            }
            return touched;
        }

        /// <summary>
        /// 首次启用单词本时（wordbook.jsonl 还不存在），从已有 history.jsonl 里把单词级错误补录进来。
        /// 之后单词本被清空时 Clear() 会写一个空文件作为标记，不会再次补录。
        /// </summary>
        public static void BackfillFromHistoryIfNew()
        {
            try
            {
                lock (_lock)
                {
                    if (File.Exists(AppConfig.WordbookPath)) return;
                    List<WordEntry> all = new List<WordEntry>();
                    Dictionary<string, WordEntry> map = new Dictionary<string, WordEntry>(StringComparer.OrdinalIgnoreCase);
                    List<HistoryEntry> hist = HistoryStore.LoadAll();
                    int added = 0;
                    foreach (HistoryEntry h in hist)
                    {
                        if (h == null || h.edits == null || h.edits.Count == 0) continue;
                        List<WordEntry> t = new List<WordEntry>();
                        MergeInto(map, all, h.original, h.edits, h.ts, t);
                        added += t.Count;
                    }
                    SaveAllUnlocked(all); // 即使没有词也写空文件，表示已完成初始化
                    if (added > 0) AppLog.Info("wordbook backfilled from history; words=" + all.Count);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("wordbook backfill failed", ex);
            }
        }

        public static List<WordEntry> LoadAll()
        {
            lock (_lock)
            {
                return LoadAllUnlocked();
            }
        }

        /// <summary>按出错次数降序、最近出现降序、拼写升序返回，供单词本窗口显示。</summary>
        public static List<WordEntry> LoadAllSorted()
        {
            List<WordEntry> all = LoadAll();
            all.Sort(delegate(WordEntry a, WordEntry b)
            {
                int r = b.count.CompareTo(a.count);
                if (r != 0) return r;
                r = string.CompareOrdinal(b.last_seen ?? "", a.last_seen ?? "");
                if (r != 0) return r;
                r = string.Compare(a.wrong ?? "", b.wrong ?? "", StringComparison.OrdinalIgnoreCase);
                if (r != 0) return r;
                return string.Compare(a.correct ?? "", b.correct ?? "", StringComparison.OrdinalIgnoreCase);
            });
            return all;
        }

        private static List<WordEntry> LoadAllUnlocked()
        {
            List<WordEntry> list = new List<WordEntry>();
            try
            {
                string path = AppConfig.WordbookPath;
                if (!File.Exists(path)) return list;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrEmpty(line)) continue;
                    try
                    {
                        WordEntry w = Ser.Deserialize<WordEntry>(line);
                        if (w == null || string.IsNullOrEmpty(w.wrong) || string.IsNullOrEmpty(w.correct)) continue;
                        if (w.count <= 0) w.count = 1;
                        if (string.IsNullOrEmpty(w.type)) w.type = "拼写";
                        list.Add(w);
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("wordbook load failed", ex);
            }
            return list;
        }

        private static void SaveAllUnlocked(List<WordEntry> all)
        {
            Directory.CreateDirectory(AppConfig.DataDir);
            StringBuilder sb = new StringBuilder();
            foreach (WordEntry w in all)
            {
                sb.Append(Ser.Serialize(w));
                sb.Append('\n');
            }
            string tmp = AppConfig.WordbookPath + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(AppConfig.WordbookPath)) File.Delete(AppConfig.WordbookPath);
            File.Move(tmp, AppConfig.WordbookPath);
        }

        /// <summary>导出 CSV（UTF-8 BOM）：wrong,correct,count,type,first_seen,last_seen,note_zh,example。</summary>
        public static void ExportCsv(List<WordEntry> list, string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("wrong,correct,count,type,first_seen,last_seen,note_zh,example");
            if (list != null)
            {
                foreach (WordEntry w in list)
                {
                    if (w == null) continue;
                    sb.Append(Csv(w.wrong)); sb.Append(',');
                    sb.Append(Csv(w.correct)); sb.Append(',');
                    sb.Append(w.count); sb.Append(',');
                    sb.Append(Csv(w.type)); sb.Append(',');
                    sb.Append(Csv(w.first_seen)); sb.Append(',');
                    sb.Append(Csv(w.last_seen)); sb.Append(',');
                    sb.Append(Csv(w.note_zh)); sb.Append(',');
                    sb.Append(Csv(w.example));
                    sb.AppendLine();
                }
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        private static string Csv(string s)
        {
            if (s == null) return "";
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>清空单词本：写一个空文件作为标记（而不是删除），这样下次启动不会从 history 再次补录。</summary>
        public static void Clear()
        {
            lock (_lock)
            {
                try
                {
                    Directory.CreateDirectory(AppConfig.DataDir);
                    File.WriteAllText(AppConfig.WordbookPath, "", new UTF8Encoding(false));
                }
                catch (Exception ex)
                {
                    AppLog.Error("wordbook clear failed", ex);
                }
                try { if (File.Exists(AppConfig.WordbookPath + ".tmp")) File.Delete(AppConfig.WordbookPath + ".tmp"); } catch { }
            }
        }

        private static string Clip(string s, int max)
        {
            if (s == null) return "";
            if (s.Length <= max) return s;
            return s.Substring(0, max) + "…";
        }
    }
}