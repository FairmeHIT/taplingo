using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace WeChatCoach
{
    /// <summary>
    /// 全局键盘低级钩子（WH_KEYBOARD_LL）：只观察、不拦截、不记录用户输入内容。
    /// 只做一件事：检测“连续按两下 Ctrl”（两次干净的 Ctrl 轻敲，中间没有按其他键），
    /// 通过 DoubleCtrlPressed 通知（在线程池线程回调）。钩子回调里不做取词/网络等耗时操作。
    /// </summary>
    public class KeyboardDoubleTapWatcher : IDisposable
    {
        public event Action DoubleCtrlPressed;

        private NativeMethods.LowLevelKeyboardProc _proc; // 必须保留引用，防止委托被 GC 后回调失效
        private IntPtr _hook = IntPtr.Zero;
        private readonly DoubleCtrlDetector _detector = new DoubleCtrlDetector();

        public bool IsInstalled { get { return _hook != IntPtr.Zero; } }

        /// <summary>必须在带消息循环的线程（UI 线程）调用。</summary>
        public bool Install()
        {
            if (_hook != IntPtr.Zero) return true;
            try
            {
                uint dbl = NativeMethods.GetDoubleClickTime();
                _detector.WindowMs = (dbl >= 200 && dbl <= 900) ? (int)dbl : 500;
                _detector.Reset();
                _proc = HookProc;
                IntPtr hMod = NativeMethods.GetModuleHandle(null);
                _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, hMod, 0);
                if (_hook == IntPtr.Zero)
                {
                    AppLog.Error("keyboard hook install failed; err=" + Marshal.GetLastWin32Error(), null);
                    return false;
                }
                AppLog.Info("keyboard hook installed; window_ms=" + _detector.WindowMs);
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error("keyboard hook install exception", ex);
                return false;
            }
        }

        public void Uninstall()
        {
            try
            {
                if (_hook != IntPtr.Zero)
                {
                    NativeMethods.UnhookWindowsHookEx(_hook);
                    _hook = IntPtr.Zero;
                }
            }
            catch { }
            _proc = null;
        }

        public void Dispose()
        {
            Uninstall();
        }

        private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    int msg = wParam.ToInt32();
                    bool down = msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN;
                    bool up = msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP;
                    if (down || up)
                    {
                        NativeMethods.KBDLLHOOKSTRUCT s = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
                        bool trigger = down
                            ? _detector.OnKeyDown((int)s.vkCode, s.time)
                            : _detector.OnKeyUp((int)s.vkCode, s.time);
                        if (trigger)
                        {
                            Action h = DoubleCtrlPressed;
                            if (h != null)
                                ThreadPool.QueueUserWorkItem(delegate { try { h(); } catch { } });
                        }
                    }
                }
                catch { }
            }
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }
    }
}