using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WeChatCoach
{
    /// <summary>RegisterHotKey 注册/注销与 WM_HOTKEY 分发。</summary>
    public class HotkeyManager : NativeWindow
    {
        public const int MainId = 0x1001;
        public const int QuitId = 0x1002;

        private bool _mainRegistered;
        private bool _quitRegistered;

        public event Action MainPressed;
        public event Action QuitPressed;

        public HotkeyManager()
        {
            CreateHandle(new CreateParams());
        }

        public bool RegisterMain(string hotkey, out string error)
        {
            error = null;
            UnregisterMain();
            uint mods, vk;
            if (!Parse(hotkey, out mods, out vk))
            {
                error = "热键格式无效：" + (hotkey ?? "") + "（示例：ctrl+alt+e）";
                return false;
            }
            if (!NativeMethods.RegisterHotKey(Handle, MainId, mods | NativeMethods.MOD_NOREPEAT, vk))
            {
                int code = Marshal.GetLastWin32Error();
                error = "注册热键 " + hotkey + " 失败（可能被其他程序占用），系统错误码 " + code;
                return false;
            }
            _mainRegistered = true;
            return true;
        }

        public bool RegisterQuit(string hotkey, out string error)
        {
            error = null;
            UnregisterQuit();
            if (string.IsNullOrEmpty(hotkey)) return true;
            uint mods, vk;
            if (!Parse(hotkey, out mods, out vk))
            {
                error = "退出热键格式无效：" + hotkey;
                return false;
            }
            if (!NativeMethods.RegisterHotKey(Handle, QuitId, mods | NativeMethods.MOD_NOREPEAT, vk))
            {
                int code = Marshal.GetLastWin32Error();
                error = "注册退出热键 " + hotkey + " 失败，系统错误码 " + code;
                return false;
            }
            _quitRegistered = true;
            return true;
        }

        public void UnregisterMain()
        {
            if (_mainRegistered)
            {
                NativeMethods.UnregisterHotKey(Handle, MainId);
                _mainRegistered = false;
            }
        }

        public void UnregisterQuit()
        {
            if (_quitRegistered)
            {
                NativeMethods.UnregisterHotKey(Handle, QuitId);
                _quitRegistered = false;
            }
        }

        public void UnregisterAll()
        {
            UnregisterMain();
            UnregisterQuit();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == MainId)
                {
                    Action h = MainPressed;
                    if (h != null) h();
                }
                else if (id == QuitId)
                {
                    Action h = QuitPressed;
                    if (h != null) h();
                }
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        /// <summary>解析 "ctrl+alt+e" 这类热键字符串。需要至少一个修饰键 + 一个按键。</summary>
        public static bool Parse(string text, out uint mods, out uint vk)
        {
            mods = 0;
            vk = 0;
            if (string.IsNullOrEmpty(text)) return false;
            string[] parts = text.ToLowerInvariant().Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) return false;
            uint m = 0;
            uint k = 0;
            bool hasKey = false;
            foreach (string raw in parts)
            {
                string p = raw.Trim();
                if (p.Length == 0) continue;
                if (p == "ctrl" || p == "control") m |= NativeMethods.MOD_CONTROL;
                else if (p == "alt") m |= NativeMethods.MOD_ALT;
                else if (p == "shift") m |= NativeMethods.MOD_SHIFT;
                else if (p == "win" || p == "windows") m |= NativeMethods.MOD_WIN;
                else
                {
                    if (hasKey) return false;
                    uint kv;
                    if (!TryParseKey(p, out kv)) return false;
                    k = kv;
                    hasKey = true;
                }
            }
            if (!hasKey || m == 0) return false;
            mods = m;
            vk = k;
            return true;
        }

        private static bool TryParseKey(string p, out uint vk)
        {
            vk = 0;
            if (p.Length == 1)
            {
                char ch = p[0];
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
                {
                    vk = (uint)char.ToUpperInvariant(ch);
                    return true;
                }
            }
            if (p.Length >= 2 && p.Length <= 3 && p[0] == 'f')
            {
                int n;
                if (int.TryParse(p.Substring(1), out n) && n >= 1 && n <= 12)
                {
                    vk = (uint)(0x70 + n - 1);
                    return true;
                }
            }
            return false;
        }
    }
}