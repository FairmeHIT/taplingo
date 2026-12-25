using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace WeChatCoach
{
    public class CaptureTarget
    {
        public IntPtr Hwnd;
        public string ProcessName;
        public string ClassName;
        public int ModsWaitMs;
    }

    public class CaptureResult
    {
        public bool Ok;
        public string Text;
        public string OldClipText;
        public bool OldClipHadText;
        public int ClipWaitMs;
        public int TotalMs;
        public bool UsedEscRetry;
        public string Error;
    }

    public class ReplaceResult
    {
        public bool Ok;
        public bool FocusOk;
        public bool ClipboardLeftCorrected;
        public bool ClipboardRestored;
        public int ReplaceMs;
        public string Error;
    }

    /// <summary>
    /// 等修饰键松开 → Ctrl+A/C 取词 → 备份/还原剪贴板 → Ctrl+A/V 回写。
    /// 只备份纯文本剪贴板；如果原剪贴板是图片/文件会被覆盖（已知限制，见 PLAN 6.2）。
    /// </summary>
    public static class TextCapture
    {
        /// <summary>等修饰键全部松开，然后返回当前前台窗口信息；超时返回 null。</summary>
        public static CaptureTarget WaitAndGetTarget(int maxWaitMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            if (!WaitModifiersReleased(maxWaitMs)) return null;
            int waitMs = (int)sw.ElapsedMilliseconds;
            IntPtr hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return null;
            CaptureTarget t = new CaptureTarget();
            t.Hwnd = hwnd;
            t.ProcessName = GetProcessName(hwnd);
            t.ClassName = GetClassName(hwnd);
            t.ModsWaitMs = waitMs;
            return t;
        }

        public static bool WaitModifiersReleased(int maxWaitMs)
        {
            int[] keys = new int[]
            {
                NativeMethods.VK_CONTROL, NativeMethods.VK_MENU, NativeMethods.VK_SHIFT,
                NativeMethods.VK_LWIN, NativeMethods.VK_RWIN
            };
            Stopwatch sw = Stopwatch.StartNew();
            while (true)
            {
                bool down = false;
                for (int i = 0; i < keys.Length; i++)
                {
                    if ((NativeMethods.GetAsyncKeyState(keys[i]) & 0x8000) != 0)
                    {
                        down = true;
                        break;
                    }
                }
                if (!down) return true;
                if (sw.ElapsedMilliseconds > maxWaitMs) return false;
                Thread.Sleep(15);
            }
        }

        public static string GetProcessName(IntPtr hwnd)
        {
            try
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0) return "";
                IntPtr h = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (h == IntPtr.Zero) return "";
                try
                {
                    StringBuilder sb = new StringBuilder(1024);
                    uint size = (uint)sb.Capacity;
                    if (NativeMethods.QueryFullProcessImageNameW(h, 0, sb, ref size))
                        return Path.GetFileName(sb.ToString()).ToLowerInvariant();
                    return "";
                }
                finally
                {
                    NativeMethods.CloseHandle(h);
                }
            }
            catch
            {
                return "";
            }
        }

        public static string GetClassName(IntPtr hwnd)
        {
            try
            {
                StringBuilder sb = new StringBuilder(256);
                int n = NativeMethods.GetClassName(hwnd, sb, sb.Capacity);
                if (n > 0) return sb.ToString(0, n);
                return "";
            }
            catch
            {
                return "";
            }
        }

        /// <summary>
        /// 备份剪贴板 → Ctrl+A/C 读输入框 → 还原剪贴板。
        /// 首次复制没让剪贴板序号变化时，发一次 Esc 再重试（Win11 记事本 Ctrl+Alt+E 会触发 Alt 菜单 keytip）。
        /// </summary>
        public static CaptureResult CopyFromTarget(CaptureTarget target, bool allowEscRetry, int copyTimeoutMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            CaptureResult r = new CaptureResult();
            bool had;
            r.OldClipText = NativeMethods.GetClipboardText(out had);
            r.OldClipHadText = had;

            uint baseSeq = NativeMethods.GetClipboardSequenceNumber();
            string text;
            int wait;
            bool ok = TryCopy(baseSeq, copyTimeoutMs, out text, out wait);
            r.ClipWaitMs = wait;
            if (!ok && allowEscRetry)
            {
                r.UsedEscRetry = true;
                NativeMethods.SendCombo(NativeMethods.VK_ESCAPE);
                Thread.Sleep(80);
                uint seq2 = NativeMethods.GetClipboardSequenceNumber();
                ok = TryCopy(seq2, copyTimeoutMs, out text, out wait);
                r.ClipWaitMs += wait;
            }

            RestoreClipboard(r.OldClipText, r.OldClipHadText);
            r.Ok = ok;
            r.Text = ok ? text : null;
            r.TotalMs = (int)sw.ElapsedMilliseconds;
            if (!ok) r.Error = "copy_failed";
            return r;
        }

        private static bool TryCopy(uint baseSeq, int timeoutMs, out string text, out int waitMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            text = null;
            NativeMethods.SendCombo(NativeMethods.VK_CONTROL, NativeMethods.VK_A);
            Thread.Sleep(70);
            NativeMethods.SendCombo(NativeMethods.VK_CONTROL, NativeMethods.VK_C);
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (NativeMethods.GetClipboardSequenceNumber() != baseSeq)
                {
                    bool had;
                    string t = NativeMethods.GetClipboardText(out had);
                    if (t != null)
                    {
                        waitMs = (int)sw.ElapsedMilliseconds;
                        text = t;
                        return true;
                    }
                }
                Thread.Sleep(15);
            }
            waitMs = (int)sw.ElapsedMilliseconds;
            return false;
        }

        /// <summary>
        /// 只复制当前选区（Ctrl+C，不按 Ctrl+A）：备份剪贴板 → Ctrl+C → 等剪贴板序号变化 → 读文本 → 还原剪贴板。
        /// 用于双击 Ctrl 划词翻译。剪贴板没有被改动时不还原（避免误清空图片/文件剪贴板）。
        /// </summary>
        public static CaptureResult CopySelection(int copyTimeoutMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            CaptureResult r = new CaptureResult();
            bool had;
            r.OldClipText = NativeMethods.GetClipboardText(out had);
            r.OldClipHadText = had;

            uint baseSeq = NativeMethods.GetClipboardSequenceNumber();
            NativeMethods.SendCombo(NativeMethods.VK_CONTROL, NativeMethods.VK_C);
            string text = null;
            int wait = 0;
            Stopwatch wsw = Stopwatch.StartNew();
            while (wsw.ElapsedMilliseconds < copyTimeoutMs)
            {
                if (NativeMethods.GetClipboardSequenceNumber() != baseSeq)
                {
                    bool avail;
                    string t = NativeMethods.GetClipboardText(out avail);
                    if (t != null)
                    {
                        text = t;
                        wait = (int)wsw.ElapsedMilliseconds;
                        break;
                    }
                }
                Thread.Sleep(15);
            }
            wait = wait == 0 ? (int)wsw.ElapsedMilliseconds : wait;
            if (NativeMethods.GetClipboardSequenceNumber() != baseSeq)
                RestoreClipboard(r.OldClipText, r.OldClipHadText);

            r.ClipWaitMs = wait;
            r.Ok = text != null;
            r.Text = text;
            r.TotalMs = (int)sw.ElapsedMilliseconds;
            if (!r.Ok) r.Error = "no_selection";
            return r;
        }

        public static void RestoreClipboard(string oldText, bool hadText)
        {
            if (hadText) NativeMethods.SetClipboardText(oldText ?? "");
            else NativeMethods.SetClipboardText(null);
        }

        /// <summary>
        /// 自动回写：写剪贴板 → 恢复并校验焦点 → Ctrl+A、Ctrl+V → 还原剪贴板。
        /// 焦点校验不过时绝不发送按键，剪贴板保留 corrected 供用户手动粘贴。
        /// </summary>
        public static ReplaceResult Replace(IntPtr hwnd, string corrected, string oldClipText, bool oldClipHadText)
        {
            Stopwatch sw = Stopwatch.StartNew();
            ReplaceResult r = new ReplaceResult();
            if (!NativeMethods.SetClipboardText(corrected))
            {
                r.Error = "clipboard_write_failed";
                r.ReplaceMs = (int)sw.ElapsedMilliseconds;
                return r;
            }

            r.FocusOk = EnsureForeground(hwnd) && NativeMethods.IsWindow(hwnd) && NativeMethods.GetForegroundWindow() == hwnd;
            if (!r.FocusOk)
            {
                r.ClipboardLeftCorrected = true;
                r.Error = "focus_failed";
                r.ReplaceMs = (int)sw.ElapsedMilliseconds;
                return r;
            }

            NativeMethods.SendCombo(NativeMethods.VK_CONTROL, NativeMethods.VK_A);
            Thread.Sleep(70);
            NativeMethods.SendCombo(NativeMethods.VK_CONTROL, NativeMethods.VK_V);
            Thread.Sleep(260);

            RestoreClipboard(oldClipText, oldClipHadText);
            r.ClipboardRestored = true;
            r.Ok = true;
            r.ReplaceMs = (int)sw.ElapsedMilliseconds;
            return r;
        }

        public static bool EnsureForeground(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd)) return false;
            if (NativeMethods.IsIconic(hwnd)) NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
            if (NativeMethods.GetForegroundWindow() == hwnd) return true;

            NativeMethods.SetForegroundWindow(hwnd);
            if (NativeMethods.GetForegroundWindow() == hwnd) return true;

            IntPtr fg = NativeMethods.GetForegroundWindow();
            uint fgPid;
            uint fgThread = fg == IntPtr.Zero ? 0 : NativeMethods.GetWindowThreadProcessId(fg, out fgPid);
            uint curThread = NativeMethods.GetCurrentThreadId();
            bool attached = false;
            if (fgThread != 0 && fgThread != curThread)
                attached = NativeMethods.AttachThreadInput(curThread, fgThread, true);
            try
            {
                NativeMethods.BringWindowToTop(hwnd);
                NativeMethods.SetForegroundWindow(hwnd);
            }
            finally
            {
                if (attached) NativeMethods.AttachThreadInput(curThread, fgThread, false);
            }

            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 300)
            {
                if (NativeMethods.GetForegroundWindow() == hwnd) return true;
                Thread.Sleep(15);
            }
            return NativeMethods.GetForegroundWindow() == hwnd;
        }
    }
}