using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WeChatCoach
{
    /// <summary>不抢焦点的顶层小窗基类：ShowWithoutActivation + WS_EX_NOACTIVATE + 忽略 WM_MOUSEACTIVATE。</summary>
    public class NoActivateForm : Form
    {
        public NoActivateForm()
        {
            this.AutoScaleMode = AutoScaleMode.None;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)3; // MA_NOACTIVATE
                return;
            }
            base.WndProc(ref m);
        }
    }

    /// <summary>轻提示 / 加载提示：无按钮、不抢焦点、2.5s 自动消失（autoClose=false 时由调用方关闭）。</summary>
    public class ToastForm : NoActivateForm
    {
        private readonly string _text;
        private readonly Font _font;
        private readonly Timer _timer;
        private int _padX = 13;
        private int _padY = 8;

        private ToastForm(string text, int durationMs)
        {
            _text = text ?? "";
            FormBorderStyle = FormBorderStyle.None;
            TopMost = true;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(38, 40, 44);
            DoubleBuffered = true;
            _font = new Font("Microsoft YaHei UI", 9.5f);
            if (durationMs > 0)
            {
                _timer = new Timer();
                _timer.Interval = durationMs;
                _timer.Tick += delegate { _timer.Stop(); Close(); };
            }
        }

        public static float DpiScale()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    float s = g.DpiX / 96f;
                    return s > 0 ? s : 1f;
                }
            }
            catch
            {
                return 1f;
            }
        }

        /// <summary>在光标附近显示一条 toast；durationMs<=0 表示不自动关闭（返回实例供调用方 Close）。</summary>
        public static ToastForm ShowText(string text, int durationMs)
        {
            NativeMethods.POINT np;
            NativeMethods.GetCursorPos(out np);
            System.Drawing.Point pt = new System.Drawing.Point(np.X, np.Y);
            Rectangle wa = Screen.FromPoint(pt).WorkingArea;
            float sc = DpiScale();
            int padX = (int)Math.Round(13 * sc);
            int padY = (int)Math.Round(8 * sc);
            ToastForm f = new ToastForm(text, durationMs);
            f._padX = padX;
            f._padY = padY;
            Size ts = TextRenderer.MeasureText(f._text, f._font, new Size((int)(380 * sc), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            int w = Math.Min((int)(440 * sc), Math.Max((int)(80 * sc), ts.Width + padX * 2));
            int h = ts.Height + padY * 2 + (int)Math.Round(2 * sc);
            f.Size = new Size(w, h);
            int x = pt.X + (int)Math.Round(14 * sc);
            int y = pt.Y + (int)Math.Round(24 * sc);
            if (x + w > wa.Right) x = wa.Right - w;
            if (x < wa.Left) x = wa.Left;
            if (y + h > wa.Bottom) y = pt.Y - h - (int)Math.Round(14 * sc);
            if (y < wa.Top) y = wa.Top;
            f.Location = new Point(x, y);
            f.Show();
            if (f._timer != null) f._timer.Start();
            return f;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            TextRenderer.DrawText(e.Graphics, _text, _font,
                new Rectangle(_padX, _padY, ClientSize.Width - _padX * 2, ClientSize.Height - _padY * 2),
                Color.White, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_timer != null) _timer.Dispose();
                if (_font != null) _font.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// 纠错讲解浮层：约 420px 宽、跟随光标、首次显示不抢焦点；不会自动消失。
    /// 点击弹窗内可选中文字并 Ctrl+C / Ctrl+A，右上角可一键复制全部或关闭；点击弹窗外或按 Esc 关闭。
    /// 内容：标题 + summary_zh + 修改点（before 红底 / after 绿底 / [type] 蓝字 / explain 灰字）+ 更自然的说法。
    /// </summary>
    public class CoachOverlay : Form
    {
        private readonly float _scale;
        private readonly Point _anchor;
        private readonly RichTextBox _rtb;
        private readonly Button _copyBtn;
        private readonly Button _closeBtn;
        private readonly Timer _copyFeedbackTimer;
        private readonly ToolTip _tip;
        private readonly Font _titleFont;
        private readonly Font _boldFont;
        private readonly Font _normalFont;
        private readonly Font _smallFont;
        private readonly Font _buttonFont;
        private NativeMethods.LowLevelMouseProc _mouseProc;
        private IntPtr _mouseHook = IntPtr.Zero;

        public CoachOverlay(Suggestion sug, bool replaced, Point anchor, List<string> learnedWords)
        {
            float scale;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { scale = g.DpiX / 96f; }
            if (scale <= 0) scale = 1f;
            _scale = scale;
            _anchor = anchor;
            this.AutoScaleMode = AutoScaleMode.None;

            FormBorderStyle = FormBorderStyle.None;
            TopMost = true;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(252, 252, 253);
            DoubleBuffered = true;
            KeyPreview = true;

            _titleFont = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            _boldFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _normalFont = new Font("Microsoft YaHei UI", 9.5f);
            _smallFont = new Font("Microsoft YaHei UI", 8.5f);
            _buttonFont = new Font("Microsoft YaHei UI", 8.5f);

            int pad = S(14);
            int formW = S(420);
            int top = S(10);
            int headerH = S(24);
            int rtbTop = top + headerH + S(4);
            int btnGap = S(4);

            _rtb = new RichTextBox();
            _rtb.ReadOnly = true;
            _rtb.BorderStyle = BorderStyle.None;
            _rtb.TabStop = false;
            _rtb.BackColor = BackColor;
            _rtb.DetectUrls = false;
            _rtb.ShortcutsEnabled = true;
            _rtb.HideSelection = false;
            _rtb.WordWrap = true;
            _rtb.ScrollBars = RichTextBoxScrollBars.None;
            _rtb.Font = _normalFont;
            _rtb.Location = new Point(pad, rtbTop);
            _rtb.Width = formW - 2 * pad;
            _rtb.Height = S(100);
            this.Controls.Add(_rtb);

            Label brand = new Label();
            brand.Text = "TapLingo";
            brand.Font = _smallFont;
            brand.ForeColor = Color.FromArgb(125, 132, 142);
            brand.AutoSize = true;
            brand.BackColor = BackColor;
            brand.Location = new Point(pad, top + S(4));
            this.Controls.Add(brand);

            _closeBtn = new Button();
            _closeBtn.Text = "×";
            _closeBtn.Font = _titleFont;
            StyleFlatButton(_closeBtn);
            _closeBtn.Size = new Size(headerH, headerH);
            _closeBtn.Location = new Point(formW - pad - _closeBtn.Width, top);
            _closeBtn.Click += delegate { Close(); };
            this.Controls.Add(_closeBtn);

            _copyBtn = new Button();
            _copyBtn.Text = "复制";
            _copyBtn.Font = _buttonFont;
            StyleFlatButton(_copyBtn);
            _copyBtn.Size = new Size(S(52), headerH);
            _copyBtn.Location = new Point(_closeBtn.Left - btnGap - _copyBtn.Width, top);
            _copyBtn.Click += delegate { CopyAll(); };
            this.Controls.Add(_copyBtn);

            _tip = new ToolTip();
            _tip.SetToolTip(_copyBtn, "复制全部内容");
            _tip.SetToolTip(_closeBtn, "关闭（Esc）");

            _copyFeedbackTimer = new Timer();
            _copyFeedbackTimer.Interval = 1200;
            _copyFeedbackTimer.Tick += delegate
            {
                _copyFeedbackTimer.Stop();
                _copyBtn.Text = "复制";
            };

            // 先让句柄就位，再填内容并测量高度（Show 之前也能算）
            IntPtr h1 = this.Handle;
            IntPtr h2 = _rtb.Handle;

            BuildContent(sug, replaced, learnedWords);

            int endIdx = _rtb.TextLength - 1;
            if (endIdx > 0 && _rtb.Text[endIdx] == '\n') endIdx--;
            int endY;
            try { endY = endIdx >= 0 ? _rtb.GetPositionFromCharIndex(endIdx).Y : 0; }
            catch { endY = S(60); }
            int full = endY + S(26);
            int maxBody = S(480) - rtbTop - pad;
            if (maxBody < S(60)) maxBody = S(60);
            if (full > maxBody)
            {
                _rtb.ScrollBars = RichTextBoxScrollBars.Vertical;
                _rtb.Height = maxBody;
            }
            else
            {
                _rtb.Height = Math.Max(S(30), full);
            }
            int formH = rtbTop + _rtb.Height + pad;

            // 保持初始显示在顶部（不因末尾追加文本/插入符位置而滚到底部）
            try { _rtb.Select(0, 0); _rtb.ScrollToCaret(); } catch { }

            Rectangle wa = Screen.FromPoint(anchor).WorkingArea;
            int x = anchor.X + S(18);
            int y = anchor.Y + S(26);
            if (x + formW > wa.Right) x = wa.Right - formW;
            if (x < wa.Left) x = wa.Left;
            if (y + formH > wa.Bottom) y = anchor.Y - formH - S(16);
            if (y < wa.Top) y = wa.Top;
            this.Bounds = new Rectangle(x, y, formW, formH);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW（不加 WS_EX_NOACTIVATE，点击后可以选中并复制）
                return cp;
            }
        }

        private static void StyleFlatButton(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 238, 246);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(219, 228, 240);
            b.BackColor = Color.FromArgb(252, 252, 253);
            b.ForeColor = Color.FromArgb(55, 65, 81);
            b.TabStop = false;
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        private void BuildContent(Suggestion sug, bool replaced, List<string> learnedWords)
        {
            _rtb.Clear();
            if (replaced)
                Append("英文修正已替换 · Ctrl+Z 可撤回\n", _titleFont, Color.FromArgb(0, 122, 62));
            else
                Append("没有发现明显错误\n", _titleFont, Color.FromArgb(24, 92, 180));
            Append("\n", _normalFont, Color.FromArgb(40, 40, 40));

            string summary = sug.summary_zh ?? "";
            if (summary.Length > 0) Append(summary + "\n", _normalFont, Color.FromArgb(40, 40, 40));

            if (replaced && sug.edits != null && sug.edits.Count > 0)
            {
                Append("\n修改点\n", _boldFont, Color.FromArgb(30, 30, 30));
                for (int i = 0; i < sug.edits.Count; i++)
                {
                    EditItem ed = sug.edits[i];
                    Append((i + 1).ToString() + ". ", _normalFont, Color.FromArgb(120, 120, 120));
                    if (!string.IsNullOrEmpty(ed.before))
                        Append(" " + ed.before + " ", _normalFont, Color.FromArgb(160, 24, 24), Color.FromArgb(255, 226, 226));
                    Append(" → ", _normalFont, Color.FromArgb(120, 120, 120));
                    if (!string.IsNullOrEmpty(ed.after))
                        Append(" " + ed.after + " ", _normalFont, Color.FromArgb(18, 112, 46), Color.FromArgb(219, 244, 223));
                    if (!string.IsNullOrEmpty(ed.type))
                        Append(" [" + ed.type + "]", _smallFont, Color.FromArgb(30, 90, 200));
                    Append("\n", _normalFont, Color.FromArgb(40, 40, 40));
                    if (!string.IsNullOrEmpty(ed.explain_zh))
                        Append("    " + ed.explain_zh + "\n", _smallFont, Color.FromArgb(105, 105, 105));
                }
            }

            if (sug.alternatives != null && sug.alternatives.Count > 0)
            {
                Append("\n更自然的说法\n", _boldFont, Color.FromArgb(30, 30, 30));
                foreach (string alt in sug.alternatives)
                    Append("· " + alt + "\n", _normalFont, Color.FromArgb(55, 55, 55));
            }

            if (replaced && learnedWords != null && learnedWords.Count > 0)
            {
                Append("\n已记入单词本\n", _boldFont, Color.FromArgb(30, 30, 30));
                foreach (string w in learnedWords)
                    Append("· " + w + "\n", _normalFont, Color.FromArgb(0, 122, 62));
            }
        }

        private void Append(string text, Font font, Color color)
        {
            Append(text, font, color, BackColor);
        }

        private void Append(string text, Font font, Color color, Color back)
        {
            _rtb.SelectionStart = _rtb.TextLength;
            _rtb.SelectionLength = 0;
            _rtb.SelectionFont = font;
            _rtb.SelectionColor = color;
            _rtb.SelectionBackColor = back;
            _rtb.AppendText(text);
        }

        private void CopyAll()
        {
            try
            {
                string text = _rtb.Text.TrimEnd('\r', '\n');
                if (text.Length > 0) Clipboard.SetText(text);
                _copyBtn.Text = "已复制";
            }
            catch (Exception ex)
            {
                AppLog.Error("overlay copy failed", ex);
                _copyBtn.Text = "复制失败";
            }
            _copyFeedbackTimer.Stop();
            _copyFeedbackTimer.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RefitAfterShown();
            InstallMouseHook();
        }

        /// <summary>Show 之后 RichTextBox 才完成换行布局，此时重新按实际内容高度调整窗体大小并保持不超出屏幕。</summary>
        private void RefitAfterShown()
        {
            int endIdx = _rtb.TextLength - 1;
            if (endIdx > 0 && _rtb.Text[endIdx] == '\n') endIdx--;
            int endY;
            try { endY = endIdx >= 0 ? _rtb.GetPositionFromCharIndex(endIdx).Y : 0; }
            catch { return; }
            int pad = S(14);
            int top = S(10);
            int headerH = S(24);
            int rtbTop = top + headerH + S(4);
            int full = endY + S(26);
            int maxBody = S(480) - rtbTop - pad;
            if (maxBody < S(60)) maxBody = S(60);
            if (full > maxBody)
            {
                _rtb.ScrollBars = RichTextBoxScrollBars.Vertical;
                _rtb.Height = maxBody;
            }
            else
            {
                _rtb.ScrollBars = RichTextBoxScrollBars.None;
                _rtb.Height = Math.Max(S(30), full);
            }
            int formH = rtbTop + _rtb.Height + pad;
            int formW = S(420);
            Rectangle wa = Screen.FromPoint(_anchor).WorkingArea;
            int x = _anchor.X + S(18);
            int y = _anchor.Y + S(26);
            if (x + formW > wa.Right) x = wa.Right - formW;
            if (x < wa.Left) x = wa.Left;
            if (y + formH > wa.Bottom) y = _anchor.Y - formH - S(16);
            if (y < wa.Top) y = wa.Top;
            this.Bounds = new Rectangle(x, y, formW, formH);
            try { _rtb.Select(0, 0); _rtb.ScrollToCaret(); } catch { }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                Close();
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(Color.FromArgb(205, 208, 214)))
                e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        private void InstallMouseHook()
        {
            if (_mouseHook != IntPtr.Zero) return;
            try
            {
                _mouseProc = MouseHookProc;
                IntPtr hMod = NativeMethods.GetModuleHandle(null);
                _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, hMod, 0);
                if (_mouseHook == IntPtr.Zero)
                    AppLog.Error("overlay mouse hook install failed; err=" + Marshal.GetLastWin32Error(), null);
            }
            catch (Exception ex)
            {
                AppLog.Error("overlay mouse hook install exception", ex);
            }
        }

        private void UninstallMouseHook()
        {
            try
            {
                if (_mouseHook != IntPtr.Zero)
                {
                    NativeMethods.UnhookWindowsHookEx(_mouseHook);
                    _mouseHook = IntPtr.Zero;
                }
            }
            catch { }
            _mouseProc = null;
        }

        private IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    int msg = wParam.ToInt32();
                    if (msg == NativeMethods.WM_LBUTTONDOWN || msg == NativeMethods.WM_RBUTTONDOWN || msg == NativeMethods.WM_MBUTTONDOWN)
                    {
                        NativeMethods.MSLLHOOKSTRUCT s = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                        Point p = new Point(s.pt.X, s.pt.Y);
                        if (!this.Bounds.Contains(p) && this.IsHandleCreated && !this.IsDisposed)
                        {
                            try { BeginInvoke(new Action(CloseFromOutside)); } catch { }
                        }
                    }
                }
                catch { }
            }
            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private void CloseFromOutside()
        {
            if (!IsDisposed) Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            UninstallMouseHook();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            UninstallMouseHook();
            if (disposing)
            {
                if (_copyFeedbackTimer != null) _copyFeedbackTimer.Dispose();
                if (_tip != null) _tip.Dispose();
                if (_titleFont != null) _titleFont.Dispose();
                if (_boldFont != null) _boldFont.Dispose();
                if (_normalFont != null) _normalFont.Dispose();
                if (_smallFont != null) _smallFont.Dispose();
                if (_buttonFont != null) _buttonFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}