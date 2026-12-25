using System;

namespace WeChatCoach
{
    /// <summary>
    /// 双击 Ctrl 判定（纯逻辑，不依赖 Win32，便于单元测试）。
    /// 一次“干净的 Ctrl 轻敲”= 按下 Ctrl 到松开 Ctrl 之间没有按过其他任何键，且按住时长不超过 MaxHoldMs。
    /// 连续两次干净轻敲，且第二次松开的时刻距第一次松开不超过 WindowMs → 返回一次 true。
    /// 按过其他任何键（Ctrl+C、Ctrl+V、Ctrl+Alt+E 等）都会作废当前轻敲并清空计时，避免快捷键误触发。
    /// </summary>
    public class DoubleCtrlDetector
    {
        public int WindowMs = 500;
        public int MaxHoldMs = 450;

        private const int VkControl = 0x11;
        private const int VkLControl = 0xA2;
        private const int VkRControl = 0xA3;

        private bool _ctrlDown;
        private bool _dirty;
        private uint _downTime;
        private bool _lastTapValid;
        private uint _lastTapTime;

        public static bool IsCtrlKey(int vk)
        {
            return vk == VkControl || vk == VkLControl || vk == VkRControl;
        }

        public void Reset()
        {
            _ctrlDown = false;
            _dirty = false;
            _lastTapValid = false;
        }

        /// <summary>按键按下；time 为毫秒计时（允许 32 位回绕）。返回 true 表示这次按下完成了“双击 Ctrl”。</summary>
        public bool OnKeyDown(int vk, uint time)
        {
            if (IsCtrlKey(vk))
            {
                if (_ctrlDown) return false; // 长按自动重复，不重置状态
                _ctrlDown = true;
                _dirty = false;
                _downTime = time;
                return false;
            }
            // 其他键：作废当前 Ctrl 轻敲，并清空上一次轻敲的计时
            _dirty = true;
            _lastTapValid = false;
            return false;
        }

        /// <summary>按键松开；返回 true 表示这一次松开完成了“双击 Ctrl”。</summary>
        public bool OnKeyUp(int vk, uint time)
        {
            if (!IsCtrlKey(vk)) return false;
            if (!_ctrlDown) return false; // 没有对应的按下（例如启动时 Ctrl 已经按着）
            _ctrlDown = false;
            if (_dirty)
            {
                _dirty = false;
                return false;
            }
            if (unchecked((uint)(time - _downTime)) > (uint)MaxHoldMs)
            {
                _lastTapValid = false; // 按住太久，不算轻敲
                return false;
            }
            if (_lastTapValid && unchecked((uint)(time - _lastTapTime)) <= (uint)WindowMs)
            {
                _lastTapValid = false;
                return true;
            }
            _lastTapValid = true;
            _lastTapTime = time;
            return false;
        }
    }
}