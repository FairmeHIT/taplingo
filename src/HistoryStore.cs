using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace WeChatCoach
{
    public class HistoryEntry
    {
        public string ts { get; set; }
        public string original { get; set; }
        public string corrected { get; set; }
        public bool is_correct { get; set; }
        public string summary_zh { get; set; }
        public List<EditItem> edits { get; set; }
        public List<string> alternatives { get; set; }
        public string action { get; set; }
        public string model { get; set; }
        public int latency_ms { get; set; }
        public string app { get; set; }
    }

    public class HistoryStats
    {
        public int Total;
        public int Replaced;
        public int Copied;
        public double AvgLatencyMs;
        public List<KeyValuePair<string, int>> TopTypes;
    }

    /// <summary>history.jsonl 追加、读取、统计、CSV 导出、轮转（>=2MB 时转为 history.1.jsonl）。</summary>
    public static class HistoryStore
    {
        private static readonly object _lock = new object();
        private static readonly JavaScriptSerializer Ser = new JavaScriptSerializer();

        public static void Append(HistoryEntry e)
        {
            try
            {
                lock (_lock)
                {
                    Directory.CreateDirectory(AppConfig.DataDir);
                    RotateIfNeeded();
                    File.AppendAllText(AppConfig.HistoryPath, Ser.Serialize(e) + "\n", new UTF8Encoding(false));
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("history append failed", ex);
            }
        }

        private static void RotateIfNeeded()
        {
            FileInfo fi = new FileInfo(AppConfig.HistoryPath);
            if (!fi.Exists || fi.Length < 2 * 1024 * 1024) return;
            if (File.Exists(AppConfig.HistoryBackupPath)) File.Delete(AppConfig.HistoryBackupPath);
            File.Move(AppConfig.HistoryPath, AppConfig.HistoryBackupPath);
        }

        public static List<HistoryEntry> LoadAll()
        {
            List<HistoryEntry> list = new List<HistoryEntry>();
            lock (_lock)
            {
                ReadFile(AppConfig.HistoryBackupPath, list);
                ReadFile(AppConfig.HistoryPath, list);
            }
            return list;
        }

        private static void ReadFile(string path, List<HistoryEntry> list)
        {
            try
            {
                if (!File.Exists(path)) return;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrEmpty(line)) continue;
                    try
                    {
                        HistoryEntry e = Ser.Deserialize<HistoryEntry>(line);
                        if (e != null) list.Add(e);
                    }
                    catch { }
                }
            }
            catch { }
        }

        public static HistoryStats ComputeStats(List<HistoryEntry> all)
        {
            HistoryStats st = new HistoryStats();
            st.Total = all == null ? 0 : all.Count;
            long latSum = 0;
            int latCount = 0;
            Dictionary<string, int> types = new Dictionary<string, int>();
            if (all != null)
            {
                foreach (HistoryEntry e in all)
                {
                    if (e.action == "replace") st.Replaced++;
                    else if (e.action == "copied") st.Copied++;
                    if (e.latency_ms > 0)
                    {
                        latSum += e.latency_ms;
                        latCount++;
                    }
                    if (e.edits != null)
                    {
                        foreach (EditItem ed in e.edits)
                        {
                            if (ed == null) continue;
                            string t = string.IsNullOrEmpty(ed.type) ? "表达" : ed.type;
                            int c;
                            types.TryGetValue(t, out c);
                            types[t] = c + 1;
                        }
                    }
                }
            }
            st.AvgLatencyMs = latCount > 0 ? (double)latSum / latCount : 0;
            List<KeyValuePair<string, int>> kv = new List<KeyValuePair<string, int>>(types);
            kv.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b)
            {
                int r = b.Value.CompareTo(a.Value);
                if (r != 0) return r;
                return string.CompareOrdinal(a.Key, b.Key);
            });
            if (kv.Count > 10) kv.RemoveRange(10, kv.Count - 10);
            st.TopTypes = kv;
            return st;
        }

        public static void ExportCsv(List<HistoryEntry> list, string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("ts,original,corrected,summary_zh,types,explains,alternatives,action");
            if (list != null)
            {
                foreach (HistoryEntry e in list)
                {
                    List<string> types = new List<string>();
                    List<string> explains = new List<string>();
                    if (e.edits != null)
                    {
                        foreach (EditItem ed in e.edits)
                        {
                            if (ed == null) continue;
                            types.Add(ed.type ?? "");
                            explains.Add((ed.before ?? "") + " -> " + (ed.after ?? "") + " : " + (ed.explain_zh ?? ""));
                        }
                    }
                    string alts = e.alternatives == null ? "" : string.Join(" | ", e.alternatives.ToArray());
                    sb.Append(Csv(e.ts)); sb.Append(',');
                    sb.Append(Csv(e.original)); sb.Append(',');
                    sb.Append(Csv(e.corrected)); sb.Append(',');
                    sb.Append(Csv(e.summary_zh)); sb.Append(',');
                    sb.Append(Csv(string.Join("|", types.ToArray()))); sb.Append(',');
                    sb.Append(Csv(string.Join("|", explains.ToArray()))); sb.Append(',');
                    sb.Append(Csv(alts)); sb.Append(',');
                    sb.Append(Csv(e.action));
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

        public static void Clear()
        {
            lock (_lock)
            {
                try { if (File.Exists(AppConfig.HistoryPath)) File.Delete(AppConfig.HistoryPath); } catch { }
                try { if (File.Exists(AppConfig.HistoryBackupPath)) File.Delete(AppConfig.HistoryBackupPath); } catch { }
            }
        }
    }
}