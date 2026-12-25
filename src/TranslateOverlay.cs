using System;
using System.Drawing;
using System.Windows.Forms;

namespace WeChatCoach
{
    /// <summary>
    /// 划词翻译浮层：约 380px 宽、跟随双击 Ctrl 时的光标位置、不抢焦点、无按钮；8 秒后淡出（悬停暂停计时），点击即关闭。
    /// 内容：标题（方向）+ 原文（灰小字）+ 译文（正文）。
    /// </summary>
    public class TranslateOverlay : NoActivateForm
    {
        private readonly float _scale;
        private readonly RichTextBox _rtb;
        private readonly Timer _closeTimer;
        private readonly Timer _fadeTimer;
        private readonly Font _titleFont;
        private readonly Font _transFont;
        private readonly Font _smallFont;
        private bool _fading;

        public TranslateOverlay(string original, string translation, TranslateDirection dir, Point anchor)
        {
            float scale;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { scale = g.DpiX / 96f; }
            if (scale <= 0) scale = 1f;
            _scale = scale;

            FormBorderStyle = FormBorderStyle.None;
            TopMost = true;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(252, 252, 253);
            DoubleBuffered = true;

            _titleFont = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            _transFont = new Font("Microsoft YaHei UI", 10.5f);
            _smallFont = new Font("Microsoft YaHei UI", 8.5f);

            _rtb = new RichTextBox();
            _rtb.ReadOnly = true;
            _rtb.BorderStyle = BorderStyle.None;
            _rtb.TabStop = false;
            _rtb.BackColor = BackColor;
            _rtb.DetectUrls = false;
            _rtb.ShortcutsEnabled = false;
            _rtb.WordWrap = true;
            _rtb.ScrollBars = RichTextBoxScrollBars.None;
            _rtb.Font = _transFont;
            this.Controls.Add(_rtb);

            int pad = S(14);
            int formW = S(380);
            _rtb.Location = new Point(pad, pad);
            _rtb.Width = formW - 2 * pad;
            _rtb.Height = S(80);

            IntPtr h1 = this.Handle;
            IntPtr h2 = _rtb.Handle;

            BuildContent(original, translation, dir);

            int endIdx = _rtb.TextLength - 1;
            if (endIdx > 0 && _rtb.Text[endIdx] == '\n') endIdx--;
            int endY;
            try { endY = endIdx >= 0 ? _rtb.GetPositionFromCharIndex(endIdx).Y : 0; }
            catch { endY = S(60); }
            int full = endY + S(26);
            int maxBody = S(480) - 2 * pad;
            if (full > maxBody)
            {
                _rtb.ScrollBars = RichTextBoxScrollBars.Vertical;
                _rtb.Height = maxBody;
            }
            else
            {
                _rtb.Height = Math.Max(S(30), full);
            }
            int formH = _rtb.Height + 2 * pad;

            Rectangle wa = Screen.FromPoint(anchor).WorkingArea;
            int x = anchor.X + S(18);
            int y = anchor.Y + S(26);
            if (x + formW > wa.Right) x = wa.Right - formW;
            if (x < wa.Left) x = wa.Left;
            if (y + formH > wa.Bottom) y = anchor.Y - formH - S(16);
            if (y < wa.Top) y = wa.Top;
            this.Bounds = new Rectangle(x, y, formW, formH);

            _closeTimer = new Timer();
            _closeTimer.Interval = 8000;
            _closeTimer.Tick += delegate { _closeTimer.Stop(); StartFade(); };
            _fadeTimer = new Timer();
            _fadeTimer.Interval = 40;
            _fadeTimer.Tick += delegate
            {
                double o = this.Opacity - 0.12;
                if (o <= 0.05)
                {
                    _fadeTimer.Stop();
                    Close();
                }
                else
                {
                    this.Opacity = o;
                }
            };
            this.MouseEnter += delegate { if (!_fadeTimer.Enabled) _closeTimer.Stop(); };
            this.MouseLeave += delegate { if (!_fadeTimer.Enabled && Visible) _closeTimer.Start(); };
            _rtb.MouseEnter += delegate { if (!_fadeTimer.Enabled) _closeTimer.Stop(); };
            _rtb.MouseLeave += delegate { if (!_fadeTimer.Enabled && Visible) _closeTimer.Start(); };
            this.MouseDown += delegate { Close(); };
            _rtb.MouseDown += delegate { Close(); };
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        private void BuildContent(string original, string translation, TranslateDirection dir)
        {
            string orig = (original ?? "").Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (orig.Length > 120) orig = orig.Substring(0, 120) + "…";
            string trans = (translation ?? "").Trim();

            _rtb.Clear();
            Append("划词翻译 · " + Translator.DirectionLabel(dir) + "\n", _titleFont, Color.FromArgb(24, 92, 180));
            Append("\n", _transFont, Color.FromArgb(40, 40, 40));
            Append("原文  " + orig + "\n", _smallFont, Color.FromArgb(110, 110, 110));
            Append("\n", _transFont, Color.FromArgb(40, 40, 40));
            Append(trans + "\n", _transFont, Color.FromArgb(28, 28, 28));
        }

        private void Append(string text, Font font, Color color)
        {
            _rtb.SelectionStart = _rtb.TextLength;
            _rtb.SelectionLength = 0;
            _rtb.SelectionFont = font;
            _rtb.SelectionColor = color;
            _rtb.SelectionBackColor = BackColor;
            _rtb.AppendText(text);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _closeTimer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(Color.FromArgb(205, 208, 214)))
                e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        private void StartFade()
        {
            if (_fading) return;
            _fading = true;
            _fadeTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_closeTimer != null) _closeTimer.Dispose();
                if (_fadeTimer != null) _fadeTimer.Dispose();
                if (_titleFont != null) _titleFont.Dispose();
                if (_transFont != null) _transFont.Dispose();
                if (_smallFont != null) _smallFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}