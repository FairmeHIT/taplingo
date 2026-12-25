using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace WeChatCoach
{
    /// <summary>单词本窗口：自动汇总写错的单词（错误拼写 → 正确拼写、次数、类型、解释、原句），支持筛选、自测遮挡、导出 CSV、清空。</summary>
    public class WordbookForm : Form
    {
        private const string HiddenText = "点击显示";

        private readonly AppConfig _cfg;
        private readonly float _scale;
        private readonly Label _lblStats;
        private readonly ListView _list;
        private readonly TextBox _detail;
        private readonly Button _btnExport;
        private readonly Button _btnClear;
        private readonly Button _btnRefresh;
        private readonly Button _btnClose;
        private readonly CheckBox _chkHide;
        private readonly TextBox _txtFilter;
        private readonly Font _statsFont;
        private readonly Font _itemFont;
        private List<WordEntry> _all = new List<WordEntry>();
        private readonly HashSet<ListViewItem> _revealed = new HashSet<ListViewItem>();

        public WordbookForm(AppConfig cfg)
        {
            _cfg = cfg;
            float scale;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { scale = g.DpiX / 96f; }
            if (scale <= 0) scale = 1f;
            _scale = scale;

            _statsFont = new Font("Microsoft YaHei UI", 9.5f);
            _itemFont = new Font("Microsoft YaHei UI", 9f);

            Text = "微信英文助手 · 单词本";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            Font = _itemFont;
            ClientSize = new Size(S(820), S(540));
            MinimumSize = new Size(S(620), S(400));

            _lblStats = new Label();
            _lblStats.Dock = DockStyle.Top;
            _lblStats.Height = S(64);
            _lblStats.Padding = new Padding(S(12), S(6), S(12), S(4));
            _lblStats.BackColor = Color.FromArgb(245, 247, 250);
            _lblStats.Font = _statsFont;
            _lblStats.TextAlign = ContentAlignment.MiddleLeft;

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Top;
            bar.Height = S(42);
            bar.FlowDirection = FlowDirection.RightToLeft;
            bar.Padding = new Padding(S(8), S(6), S(8), S(4));
            bar.BackColor = Color.FromArgb(245, 247, 250);
            bar.WrapContents = false;

            _btnClose = MakeBarButton("关闭", S(68));
            _btnClose.Click += delegate { Close(); };
            _btnRefresh = MakeBarButton("刷新", S(68));
            _btnRefresh.Click += delegate { RefreshData(); };
            _btnClear = MakeBarButton("清空单词本", S(100));
            _btnClear.Click += OnClear;
            _btnExport = MakeBarButton("导出 CSV", S(90));
            _btnExport.Click += OnExport;

            _chkHide = new CheckBox();
            _chkHide.Text = "自测：遮住正确拼写";
            _chkHide.AutoSize = true;
            _chkHide.Font = _itemFont;
            _chkHide.Margin = new Padding(S(10), S(12), S(6), 0);
            _chkHide.CheckedChanged += delegate { RefreshList(); };

            _txtFilter = new TextBox();
            _txtFilter.Width = S(130);
            _txtFilter.Font = _itemFont;
            _txtFilter.Margin = new Padding(S(2), S(8), S(4), 0);
            _txtFilter.TextChanged += delegate { RefreshList(); };

            Label lblFilter = new Label();
            lblFilter.Text = "筛选：";
            lblFilter.AutoSize = true;
            lblFilter.Font = _itemFont;
            lblFilter.Margin = new Padding(S(6), S(12), S(0), 0);

            // RightToLeft：先加的在最右，后加的在最左
            bar.Controls.Add(_btnClose);
            bar.Controls.Add(_btnRefresh);
            bar.Controls.Add(_btnClear);
            bar.Controls.Add(_btnExport);
            bar.Controls.Add(_chkHide);
            bar.Controls.Add(_txtFilter);
            bar.Controls.Add(lblFilter);

            _detail = new TextBox();
            _detail.Dock = DockStyle.Bottom;
            _detail.Height = S(124);
            _detail.Multiline = true;
            _detail.ReadOnly = true;
            _detail.ScrollBars = ScrollBars.Vertical;
            _detail.BackColor = Color.FromArgb(252, 252, 253);
            _detail.Font = _itemFont;

            _list = new ListView();
            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.MultiSelect = false;
            _list.HideSelection = false;
            _list.Font = _itemFont;
            _list.Columns.Add("错误拼写", S(150));
            _list.Columns.Add("正确拼写", S(150));
            _list.Columns.Add("次数", S(56));
            _list.Columns.Add("类型", S(64));
            _list.Columns.Add("最近出现", S(112));
            _list.Columns.Add("中文解释", -2);
            _list.SelectedIndexChanged += delegate { ShowSelected(); };
            _list.MouseClick += OnListMouseClick;

            // Dock 布局：Fill 先加，然后 Bottom、Top（后加的最后布局）
            Controls.Add(_list);
            Controls.Add(_detail);
            Controls.Add(bar);
            Controls.Add(_lblStats);

            Load += delegate { RefreshData(); };
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        private Button MakeBarButton(string text, int width)
        {
            Button b = new Button();
            b.Text = text;
            b.Width = width;
            b.Height = S(28);
            b.Font = _itemFont;
            b.FlatStyle = FlatStyle.System;
            b.Margin = new Padding(S(4), 0, S(4), 0);
            return b;
        }

        public void RefreshData()
        {
            _all = WordbookStore.LoadAllSorted();
            int totalHits = 0;
            for (int i = 0; i < _all.Count; i++) totalHits += _all[i].count;
            StringBuilder sb = new StringBuilder();
            if (_all.Count == 0)
            {
                sb.Append("还没有单词记录。在微信输入框写英文并按热键，拼错的单词会自动收进来。");
            }
            else
            {
                sb.Append("共 " + _all.Count + " 个单词 · 累计出错 " + totalHits + " 次 · 最常拼错：" + _all[0].wrong + " → " + _all[0].correct + "（" + _all[0].count + " 次）");
                sb.Append("\n单词级错误会自动收进来，按出错次数排序；勾选“自测”可遮住正确拼写自我检查。");
            }
            _lblStats.Text = sb.ToString();
            RefreshList();
        }

        private void RefreshList()
        {
            _revealed.Clear();
            string filter = _txtFilter.Text == null ? "" : _txtFilter.Text.Trim();
            _list.BeginUpdate();
            _list.Items.Clear();
            for (int i = 0; i < _all.Count; i++)
            {
                WordEntry w = _all[i];
                if (filter.Length > 0 && !Matches(w, filter)) continue;
                ListViewItem it = new ListViewItem(w.wrong ?? "");
                it.SubItems.Add(_chkHide.Checked ? HiddenText : (w.correct ?? ""));
                it.SubItems.Add(w.count.ToString());
                it.SubItems.Add(w.type ?? "");
                it.SubItems.Add(ShortTime(w.last_seen));
                it.SubItems.Add(_chkHide.Checked ? "" : (w.note_zh ?? "").Replace("\r", " ").Replace("\n", " "));
                it.Tag = w;
                _list.Items.Add(it);
            }
            _list.EndUpdate();
            _detail.Text = "";
        }

        private static bool Matches(WordEntry w, string filter)
        {
            if (Contains(w.wrong, filter) || Contains(w.correct, filter) || Contains(w.note_zh, filter) || Contains(w.type, filter)) return true;
            return false;
        }

        private static bool Contains(string s, string filter)
        {
            if (string.IsNullOrEmpty(s)) return false;
            return s.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string ShortTime(string ts)
        {
            if (string.IsNullOrEmpty(ts)) return "";
            if (ts.Length >= 16) return ts.Substring(5, 11).Replace('T', ' ');
            return ts;
        }

        private static string FullTime(string ts)
        {
            if (string.IsNullOrEmpty(ts)) return "";
            string t = ts.Replace('T', ' ');
            int plus = t.IndexOf('+');
            if (plus >= 19) t = t.Substring(0, 19);
            return t;
        }

        private void OnListMouseClick(object sender, MouseEventArgs e)
        {
            if (!_chkHide.Checked || e.Button != MouseButtons.Left) return;
            ListViewHitTestInfo hit = _list.HitTest(e.Location);
            if (hit.Item == null) return;
            int col = -1;
            if (hit.SubItem != null) col = hit.Item.SubItems.IndexOf(hit.SubItem);
            if (col == 1)
            {
                if (e.Clicks == 1) ToggleReveal(hit.Item);
            }
            else if (e.Clicks >= 2)
            {
                ToggleReveal(hit.Item);
            }
        }

        private void ToggleReveal(ListViewItem item)
        {
            WordEntry w = item.Tag as WordEntry;
            if (w == null) return;
            if (_revealed.Contains(item))
            {
                _revealed.Remove(item);
                item.SubItems[1].Text = HiddenText;
                item.SubItems[5].Text = "";
            }
            else
            {
                _revealed.Add(item);
                item.SubItems[1].Text = w.correct ?? "";
                item.SubItems[5].Text = (w.note_zh ?? "").Replace("\r", " ").Replace("\n", " ");
            }
            ShowSelected();
        }

        private void ShowSelected()
        {
            if (_list.SelectedItems.Count == 0)
            {
                _detail.Text = "";
                return;
            }
            ListViewItem it = _list.SelectedItems[0];
            WordEntry w = it.Tag as WordEntry;
            if (w == null)
            {
                _detail.Text = "";
                return;
            }
            if (_chkHide.Checked && !_revealed.Contains(it))
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("自测模式：先在心里回忆正确拼写，再点击“正确拼写”一栏（或双击该行）查看答案。");
                sb.AppendLine();
                sb.AppendLine("原句：" + (w.example ?? ""));
                _detail.Text = sb.ToString();
                return;
            }
            _detail.Text = BuildDetail(w);
        }

        private static string BuildDetail(WordEntry w)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("错误拼写：" + (w.wrong ?? "") + "    正确拼写：" + (w.correct ?? ""));
            sb.AppendLine("出现次数：" + w.count + " 次    类型：" + (w.type ?? ""));
            if (!string.IsNullOrEmpty(w.note_zh)) sb.AppendLine("解释：" + w.note_zh);
            if (!string.IsNullOrEmpty(w.example)) sb.AppendLine("原句：" + w.example);
            sb.Append("首次出现：" + FullTime(w.first_seen) + "    最近出现：" + FullTime(w.last_seen));
            return sb.ToString();
        }

        private void OnExport(object sender, EventArgs e)
        {
            if (_all == null || _all.Count == 0)
            {
                MessageBox.Show(this, "单词本还是空的，没有可导出的内容。", "导出单词本", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "导出单词本 CSV";
                dlg.Filter = "CSV 文件 (*.csv)|*.csv";
                dlg.FileName = "WeChatCoach-wordbook-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".csv";
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        WordbookStore.ExportCsv(_all, dlg.FileName);
                        MessageBox.Show(this, "已导出 " + _all.Count + " 个单词到：\n" + dlg.FileName, "导出单词本", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, "导出失败：" + ex.Message, "导出单词本", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void OnClear(object sender, EventArgs e)
        {
            if (_all == null || _all.Count == 0)
            {
                MessageBox.Show(this, "单词本已经是空的。", "清空单词本", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, "确定清空单词本里的 " + _all.Count + " 个单词吗？此操作不可恢复。", "清空单词本", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                WordbookStore.Clear();
                RefreshData();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_statsFont != null) _statsFont.Dispose();
                if (_itemFont != null) _itemFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}