using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace WeChatCoach
{
    /// <summary>历史与统计窗口：总次数/替换数/平均耗时/高频错误类型 Top10 + 最近 100 条 + 详情 + 导出 CSV + 清空。</summary>
    public class HistoryForm : Form
    {
        private readonly AppConfig _cfg;
        private readonly float _scale;
        private readonly Label _lblStats;
        private readonly ListView _list;
        private readonly TextBox _detail;
        private readonly Button _btnExport;
        private readonly Button _btnClear;
        private readonly Button _btnRefresh;
        private readonly Button _btnClose;
        private readonly Font _statsFont;
        private readonly Font _itemFont;
        private List<HistoryEntry> _all = new List<HistoryEntry>();

        public HistoryForm(AppConfig cfg)
        {
            _cfg = cfg;
            float scale;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { scale = g.DpiX / 96f; }
            if (scale <= 0) scale = 1f;
            _scale = scale;

            _statsFont = new Font("Microsoft YaHei UI", 9.5f);
            _itemFont = new Font("Microsoft YaHei UI", 9f);

            Text = "微信英文助手 · 历史与统计";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            Font = _itemFont;
            ClientSize = new Size(S(780), S(520));
            MinimumSize = new Size(S(580), S(380));

            _lblStats = new Label();
            _lblStats.Dock = DockStyle.Top;
            _lblStats.Height = S(78);
            _lblStats.Padding = new Padding(S(12), S(8), S(12), S(6));
            _lblStats.BackColor = Color.FromArgb(245, 247, 250);
            _lblStats.Font = _statsFont;
            _lblStats.TextAlign = ContentAlignment.MiddleLeft;

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Top;
            bar.Height = S(42);
            bar.FlowDirection = FlowDirection.RightToLeft;
            bar.Padding = new Padding(S(8), S(6), S(8), S(4));
            bar.BackColor = Color.FromArgb(245, 247, 250);

            _btnClose = MakeBarButton("关闭", S(68));
            _btnClose.Click += delegate { Close(); };
            _btnRefresh = MakeBarButton("刷新", S(68));
            _btnRefresh.Click += delegate { RefreshData(); };
            _btnClear = MakeBarButton("清空历史", S(90));
            _btnClear.Click += OnClear;
            _btnExport = MakeBarButton("导出 CSV", S(90));
            _btnExport.Click += OnExport;
            bar.Controls.Add(_btnClose);
            bar.Controls.Add(_btnRefresh);
            bar.Controls.Add(_btnClear);
            bar.Controls.Add(_btnExport);

            _detail = new TextBox();
            _detail.Dock = DockStyle.Bottom;
            _detail.Height = S(132);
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
            _list.Columns.Add("时间", S(120));
            _list.Columns.Add("原文", S(230));
            _list.Columns.Add("修改后", S(230));
            _list.Columns.Add("总评", -2);
            _list.SelectedIndexChanged += delegate { ShowSelected(); };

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
            _all = HistoryStore.LoadAll();
            HistoryStats st = HistoryStore.ComputeStats(_all);
            StringBuilder sb = new StringBuilder();
            sb.Append("累计 " + st.Total + " 次 · 已替换 " + st.Replaced + " 次 · 已复制 " + st.Copied + " 次 · 平均耗时 " + (st.AvgLatencyMs / 1000.0).ToString("0.0") + " s");
            sb.Append("\n高频错误类型：");
            if (st.TopTypes == null || st.TopTypes.Count == 0)
            {
                sb.Append("暂无");
            }
            else
            {
                for (int i = 0; i < st.TopTypes.Count; i++)
                {
                    if (i > 0) sb.Append(" · ");
                    sb.Append(st.TopTypes[i].Key + " " + st.TopTypes[i].Value);
                }
            }
            _lblStats.Text = sb.ToString();

            _list.BeginUpdate();
            _list.Items.Clear();
            for (int i = _all.Count - 1; i >= 0 && _list.Items.Count < 100; i--)
            {
                HistoryEntry e = _all[i];
                ListViewItem it = new ListViewItem(ShortTime(e.ts));
                it.SubItems.Add((e.original ?? "").Replace("\r", " ").Replace("\n", " "));
                it.SubItems.Add((e.corrected ?? "").Replace("\r", " ").Replace("\n", " "));
                it.SubItems.Add((e.summary_zh ?? "").Replace("\r", " ").Replace("\n", " "));
                it.Tag = e;
                _list.Items.Add(it);
            }
            _list.EndUpdate();
            _detail.Text = "";
        }

        private static string ShortTime(string ts)
        {
            if (string.IsNullOrEmpty(ts)) return "";
            if (ts.Length >= 16) return ts.Substring(5, 11).Replace('T', ' ');
            return ts;
        }

        private void ShowSelected()
        {
            if (_list.SelectedItems.Count == 0)
            {
                _detail.Text = "";
                return;
            }
            HistoryEntry e = _list.SelectedItems[0].Tag as HistoryEntry;
            if (e == null)
            {
                _detail.Text = "";
                return;
            }
            _detail.Text = BuildDetail(e);
        }

        private static string BuildDetail(HistoryEntry e)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("原文：" + (e.original ?? ""));
            sb.AppendLine("修改后：" + (e.corrected ?? ""));
            if (!string.IsNullOrEmpty(e.summary_zh)) sb.AppendLine("总评：" + e.summary_zh);
            if (e.edits != null && e.edits.Count > 0)
            {
                sb.AppendLine("修改点：");
                int n = 1;
                foreach (EditItem ed in e.edits)
                {
                    if (ed == null) continue;
                    sb.AppendLine("  " + n + ". " + (ed.before ?? "") + " → " + (ed.after ?? "") + " [" + (ed.type ?? "") + "] " + (ed.explain_zh ?? ""));
                    n++;
                }
            }
            if (e.alternatives != null && e.alternatives.Count > 0)
                sb.AppendLine("更自然的说法：" + string.Join(" | ", e.alternatives.ToArray()));
            sb.Append("时间：" + (e.ts ?? "") + "　耗时：" + e.latency_ms + "ms　模型：" + (e.model ?? "") + "　动作：" + (e.action ?? "") + "　应用：" + (e.app ?? ""));
            return sb.ToString();
        }

        private void OnExport(object sender, EventArgs e)
        {
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "导出历史 CSV";
                dlg.Filter = "CSV 文件 (*.csv)|*.csv";
                dlg.FileName = "WeChatCoach-history-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".csv";
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        HistoryStore.ExportCsv(_all, dlg.FileName);
                        MessageBox.Show(this, "已导出 " + _all.Count + " 条到：\n" + dlg.FileName, "导出历史", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, "导出失败：" + ex.Message, "导出历史", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void OnClear(object sender, EventArgs e)
        {
            if (_all == null || _all.Count == 0)
            {
                MessageBox.Show(this, "暂无历史记录。", "清空历史", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, "确定清空全部本地历史记录吗？此操作不可恢复。", "清空历史", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                HistoryStore.Clear();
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