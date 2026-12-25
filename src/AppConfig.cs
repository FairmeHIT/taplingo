using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace WeChatCoach
{
    /// <summary>config.json 读写、DPAPI secret、默认值。属性名与 JSON 字段名一致（lower_snake）。</summary>
    public class AppConfig
    {
        public string base_url { get; set; }
        public string model { get; set; }
        public string hotkey { get; set; }
        public string quit_hotkey { get; set; }
        public bool only_wechat { get; set; }
        public string[] allowed_processes { get; set; }
        public int timeout_seconds { get; set; }
        public int max_chars { get; set; }
        public int max_tokens { get; set; }
        public double temperature { get; set; }
        public bool json_mode { get; set; }
        public bool save_history { get; set; }
        public int max_history_entries { get; set; }

        public static string DataDir
        {
            get
            {
                // 可用 WECHAT_COACH_DATA_DIR 指定独立数据目录（便携使用 / 自动化测试隔离）
                string over = Environment.GetEnvironmentVariable("WECHAT_COACH_DATA_DIR");
                if (!string.IsNullOrEmpty(over)) return over;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WeChatEnglishCoach");
            }
        }

        public static string ConfigPath { get { return Path.Combine(DataDir, "config.json"); } }
        public static string SecretPath { get { return Path.Combine(DataDir, "secret.dat"); } }
        public static string HistoryPath { get { return Path.Combine(DataDir, "history.jsonl"); } }
        public static string HistoryBackupPath { get { return Path.Combine(DataDir, "history.1.jsonl"); } }
        public static string WordbookPath { get { return Path.Combine(DataDir, "wordbook.jsonl"); } }
        public static string LogPath { get { return Path.Combine(DataDir, "app.log"); } }

        public static AppConfig CreateDefault()
        {
            AppConfig c = new AppConfig();
            c.base_url = "https://api.deepseek.com/v1";
            c.model = "deepseek-chat";
            c.hotkey = "ctrl+alt+e";
            c.quit_hotkey = "ctrl+alt+q";
            c.only_wechat = true;
            c.allowed_processes = new string[] { "weixin.exe", "wechat.exe" };
            c.timeout_seconds = 20;
            c.max_chars = 1500;
            c.max_tokens = 900;
            c.temperature = 0.2;
            c.json_mode = true;
            c.save_history = true;
            c.max_history_entries = 5000;
            return c;
        }

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    AppConfig c = ser.Deserialize<AppConfig>(json);
                    if (c != null)
                    {
                        c.Normalize();
                        return c;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("config load failed, using defaults", ex);
            }
            return CreateDefault();
        }

        public void Normalize()
        {
            AppConfig d = CreateDefault();
            if (string.IsNullOrEmpty(base_url)) base_url = d.base_url;
            base_url = base_url.Trim().TrimEnd('/');
            if (string.IsNullOrEmpty(model)) model = d.model;
            if (string.IsNullOrEmpty(hotkey)) hotkey = d.hotkey;
            if (string.IsNullOrEmpty(quit_hotkey)) quit_hotkey = d.quit_hotkey;
            if (allowed_processes == null || allowed_processes.Length == 0) allowed_processes = d.allowed_processes;
            for (int i = 0; i < allowed_processes.Length; i++)
                allowed_processes[i] = (allowed_processes[i] ?? "").Trim().ToLowerInvariant();
            if (timeout_seconds < 5 || timeout_seconds > 120) timeout_seconds = 20;
            if (max_chars < 100 || max_chars > 10000) max_chars = 1500;
            if (max_tokens < 100 || max_tokens > 4000) max_tokens = 900;
            if (temperature < 0 || temperature > 1.5) temperature = 0.2;
            if (max_history_entries < 100) max_history_entries = 5000;
        }

        public AppConfig Clone()
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            AppConfig copy = ser.Deserialize<AppConfig>(ser.Serialize(this));
            if (copy == null) return CreateDefault();
            copy.Normalize();
            return copy;
        }

        public void Save()
        {
            Normalize();
            try
            {
                Directory.CreateDirectory(DataDir);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(this);
                string tmp = ConfigPath + ".tmp";
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                if (File.Exists(ConfigPath)) File.Delete(ConfigPath);
                File.Move(tmp, ConfigPath);
            }
            catch (Exception ex)
            {
                AppLog.Error("config save failed", ex);
            }
        }

        // ---- API Key（DPAPI CurrentUser 加密保存到 secret.dat）----

        public static bool SaveSecret(string key)
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                byte[] raw = Encoding.UTF8.GetBytes(key ?? "");
                byte[] enc = ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser);
                File.WriteAllText(SecretPath, Convert.ToBase64String(enc), new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error("secret save failed", ex);
                return false;
            }
        }

        public static string LoadSecret()
        {
            try
            {
                if (!File.Exists(SecretPath)) return null;
                byte[] enc = Convert.FromBase64String(File.ReadAllText(SecretPath).Trim());
                byte[] raw = ProtectedData.Unprotect(enc, null, DataProtectionScope.CurrentUser);
                string s = Encoding.UTF8.GetString(raw);
                return s.Trim();
            }
            catch (Exception ex)
            {
                AppLog.Error("secret load failed (ignored)", ex);
                return null;
            }
        }

        public static bool HasEnvKey
        {
            get
            {
                return !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WECHAT_COACH_API_KEY"))
                    || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY"));
            }
        }

        /// <summary>Key 优先级：WECHAT_COACH_API_KEY → DEEPSEEK_API_KEY → secret.dat。</summary>
        public static string ResolveApiKey()
        {
            string k = Environment.GetEnvironmentVariable("WECHAT_COACH_API_KEY");
            if (!string.IsNullOrEmpty(k) && k.Trim().Length > 0) return k.Trim();
            k = Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY");
            if (!string.IsNullOrEmpty(k) && k.Trim().Length > 0) return k.Trim();
            k = LoadSecret();
            if (!string.IsNullOrEmpty(k) && k.Trim().Length > 0) return k.Trim();
            return null;
        }
    }

    /// <summary>轻量日志：只记录启动、热键、错误码、耗时、字符数；不记录原文/Key。</summary>
    public static class AppLog
    {
        private static readonly object _lock = new object();
        public static bool DebugMode;

        public static void Info(string msg)
        {
            Write("INFO", msg);
        }

        public static void Error(string msg, Exception ex)
        {
            string s = msg;
            if (ex != null) s += " | " + (DebugMode ? ex.ToString() : ex.GetType().Name + ": " + ex.Message);
            Write("ERROR", s);
        }

        private static void Write(string level, string msg)
        {
            try
            {
                lock (_lock)
                {
                    Directory.CreateDirectory(AppConfig.DataDir);
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + level + "] " + msg + "\r\n";
                    FileInfo fi = new FileInfo(AppConfig.LogPath);
                    if (fi.Exists && fi.Length > 512 * 1024) fi.Delete();
                    File.AppendAllText(AppConfig.LogPath, line, new UTF8Encoding(false));
                }
            }
            catch
            {
            }
        }
    }
}