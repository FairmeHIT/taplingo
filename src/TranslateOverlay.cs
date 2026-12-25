using System;
using System.Drawing;
using System.Windows.Forms;

namespace WeChatCoach
{
    /// <summary>
    /// 划词翻译浮层：约 380px 宽、跟随双击 Ctrl 时的光标位置、首次显示不抢焦点；不会自动消失。
    /// 点击弹窗内可选中文字并 Ctrl+C / Ctrl+A，右上角可一键复制全部或关闭；点击弹窗外或按 Esc 关闭。
    /// 内容：标题（方向）+ 原文（灰小字）+ 译文（正文）。
    /// </summary>
    public class TranslateOverlay : CopyableOverlayForm
    {
        private readonly Font _titleFont;
        private readonly Font _transFont;
        private readonly Font _smallFont;

        public TranslateOverlay(string original, string translation, TranslateDirection dir, Point anchor)
            : base(380, anchor)
        {
            _titleFont = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            _transFont = new Font("Microsoft YaHei UI", 10.5f);
            _smallFont = new Font("Microsoft YaHei UI", 8.5f);
            Rtb.Font = _transFont;

            BuildContent(original, translation, dir);
            FinishLayout();
        }

        private void BuildContent(string original, string translation, TranslateDirection dir)
        {
            string orig = (original ?? "").Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (orig.Length > 120) orig = orig.Substring(0, 120) + "…";
            string trans = (translation ?? "").Trim();

            Rtb.Clear();
            Append("划词翻译 · " + Translator.DirectionLabel(dir) + "\n", _titleFont, Color.FromArgb(24, 92, 180));
            Append("\n", _transFont, Color.FromArgb(40, 40, 40));
            Append("原文  " + orig + "\n", _smallFont, Color.FromArgb(110, 110, 110));
            Append("\n", _transFont, Color.FromArgb(40, 40, 40));
            Append(trans + "\n", _transFont, Color.FromArgb(28, 28, 28));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_titleFont != null) _titleFont.Dispose();
                if (_transFont != null) _transFont.Dispose();
                if (_smallFont != null) _smallFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}