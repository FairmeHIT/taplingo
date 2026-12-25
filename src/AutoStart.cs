using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace WeChatCoach
{
    /// <summary>当前用户开机自启：写入 HKCU\...\Run，无需管理员权限；exe 移动后下次启动自动修正路径。</summary>
    public static class AutoStart
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string ValueName = "TapLingo";

        public static string Command
        {
            get { return "\"" + Application.ExecutablePath + "\""; }
        }

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (k == null) return false;
                    return !string.IsNullOrEmpty(k.GetValue(ValueName) as string);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("autostart read failed", ex);
                return false;
            }
        }

        public static bool SetEnabled(bool enabled)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (k == null) return false;
                    if (enabled) k.SetValue(ValueName, Command, RegistryValueKind.String);
                    else if (k.GetValue(ValueName) != null) k.DeleteValue(ValueName, false);
                }
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error("autostart write failed", ex);
                return false;
            }
        }

        /// <summary>已启用自启但 exe 被移动过时，把启动项路径更新为当前 exe；未启用时不改动注册表。</summary>
        public static void RepairPathIfEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (k == null) return;
                    string existing = k.GetValue(ValueName) as string;
                    if (string.IsNullOrEmpty(existing)) return;
                    if (!string.Equals(existing.Trim(), Command, StringComparison.OrdinalIgnoreCase))
                        SetEnabled(true);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("autostart repair failed", ex);
            }
        }
    }
}