using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace WeChatCoach
{
    /// <summary>设置窗口：首次只填 API Key，其余（Base URL / 模型 / 热键 / 允许进程 / 超时）放高级区按需改。</summary>
    public class SettingsForm : Form
    {
        private readonly AppConfig _cfg;
        private readonly float _scale;
        private readonly Font _font;
        private readonly Font _smallFont;
        private readonly Font _hintFont;

        private readonly TextBox _txtKey;
        private readonly Label _lblKeyHint;
        private readonly TextBox _txtBaseUrl;
        private readonly TextBox _txtModel;
        private readonly TextBox _txtHotkey;
        private readonly TextBox _txtTimeout;
        private readonly CheckBox _chkOnlyWechat;
        private readonly CheckBox _chkSaveHistory;
        private readonly CheckBox _chkAutoStart;
        private readonly TextBox _txtProcs;
        private readonly Label _lblStatus;
        private readonly Button _btnSave;
        private readonly Button _btnTest;
        private readonly Button _btnOpenDir;
        private readonly Button _btnClose;
        private bool _testing;

        public event Action Saved;

        public SettingsForm(AppConfig cfg, string hint)
        {
            _cfg = cfg;

            float scale;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { scale = g.DpiX / 96f; }
            if (scale <= 0) scale = 1f;
            _scale = scale;
            _font = new Font("Microsoft YaHei UI", 9.5f);
            _smallFont = new Font("Microsoft YaHei UI", 8.5f);
            _hintFont = new Font("Microsoft YaHei UI", 9f);

            Text = "微信英文助手 · 设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = _font;
            BackColor = Color.FromArgb(250, 250, 251);
            ClientSize = new Size(S(580), S(490));

            int labelX = S(14);
            int inputX = S(136);
            int inputW = S(428);

            AddLabel("API Key", labelX, S(19));
            _txtKey = AddText("", inputX, S(15), inputW, S(26));
            _txtKey.UseSystemPasswordChar = true;
            _lblKeyHint = AddLabel("", inputX, S(44), inputW);
            _lblKeyHint.Font = _hintFont;
            _lblKeyHint.ForeColor = Color.FromArgb(110, 110, 110);
            RefreshKeyHint();

            AddLabel("Base URL", labelX, S(77));
            _txtBaseUrl = AddText(cfg.base_url, inputX, S(73), inputW, S(26));

            AddLabel("模型", labelX, S(112));
            _txtModel = AddText(cfg.model, inputX, S(108), inputW, S(26));

            AddLabel("热键", labelX, S(147));
            _txtHotkey = AddText(cfg.hotkey, inputX, S(143), S(160), S(26));
            Label hkHint = AddLabel("格式：ctrl+alt+e / ctrl+shift+j / alt+f9", inputX + S(170), S(148), inputW - S(170));
            hkHint.Font = _hintFont;
            hkHint.ForeColor = Color.FromArgb(120, 120, 120);

            AddLabel("超时（秒）", labelX, S(182));
            _txtTimeout = AddText(cfg.timeout_seconds.ToString(), inputX, S(178), S(70), S(26));

            _chkOnlyWechat = new CheckBox();
            _chkOnlyWechat.Text = "仅微信窗口触发热键纠错（划词翻译始终全局）";
            _chkOnlyWechat.AutoSize = true;
            _chkOnlyWechat.Location = new Point(inputX, S(216));
            _chkOnlyWechat.BackColor = Color.Transparent;
            _chkOnlyWechat.Checked = cfg.only_wechat;
            Controls.Add(_chkOnlyWechat);

            _chkSaveHistory = new CheckBox();
            _chkSaveHistory.Text = "保存本地学习记录（history.jsonl，可在“历史与统计”清空）";
            _chkSaveHistory.AutoSize = true;
            _chkSaveHistory.Location = new Point(inputX, S(244));
            _chkSaveHistory.BackColor = Color.Transparent;
            _chkSaveHistory.Checked = cfg.save_history;
            Controls.Add(_chkSaveHistory);

            _chkAutoStart = new CheckBox();
            _chkAutoStart.Text = "开机自启（登录 Windows 后在托盘静默运行，无需管理员权限）";
            _chkAutoStart.AutoSize = true;
            _chkAutoStart.Location = new Point(inputX, S(272));
            _chkAutoStart.BackColor = Color.Transparent;
            _chkAutoStart.Checked = AutoStart.IsEnabled();
            Controls.Add(_chkAutoStart);

            AddLabel("允许进程", labelX, S(307));
            _txtProcs = AddText(string.Join(", ", cfg.allowed_processes ?? new string[0]), inputX, S(303), inputW, S(26));

            Label note = new Label();
            note.Text = "说明：API Key 用 Windows DPAPI 加密保存在本机（secret.dat），不写进配置与日志；发往模型的只有当前这一条英文。"
                + "剪贴板只备份纯文本，如果原来是图片或文件会被清空。";
            note.Font = _hintFont;
            note.ForeColor = Color.FromArgb(110, 110, 110);
            note.Location = new Point(labelX, S(342));
            note.Size = new Size(S(552), S(46));
            Controls.Add(note);

            _lblStatus = new Label();
            _lblStatus.Font = _hintFont;
            _lblStatus.Location = new Point(labelX, S(396));
            _lblStatus.Size = new Size(S(552), S(42));
            _lblStatus.ForeColor = Color.FromArgb(90, 90, 90);
            Controls.Add(_lblStatus);

            _btnSave = MakeButton("保存", labelX, S(448), S(80));
            _btnSave.Click += OnSave;
            _btnTest = MakeButton("测试连接", S(102), S(448), S(96));
            _btnTest.Click += OnTest;
            _btnOpenDir = MakeButton("打开数据目录", S(206), S(448), S(116));
            _btnOpenDir.Click += OnOpenDir;
            _btnClose = MakeButton("关闭", S(470), S(448), S(94));
            _btnClose.Click += delegate { Close(); };

            AcceptButton = _btnSave;
            CancelButton = _btnClose;

            if (!string.IsNullOrEmpty(hint)) SetStatus(hint, Color.FromArgb(24, 92, 180));
            Shown += delegate { _txtKey.Focus(); };
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        private void RefreshKeyHint()
        {
            if (AppConfig.HasEnvKey)
            {
                _lblKeyHint.Text = "已从环境变量读取 Key（此框留空即可）。";
                return;
            }
            string stored = AppConfig.LoadSecret();
            if (!string.IsNullOrEmpty(stored)) _lblKeyHint.Text = "已配置（已加密保存）。留空表示不修改。";
            else _lblKeyHint.Text = "未配置：请粘贴 DeepSeek API Key（只需填这一次）。";
        }

        private Label AddLabel(string text, int x, int y)
        {
            // 默认宽度到输入列左侧为止，避免透明 Label 盖在 TextBox 上挡住点击
            Label l = AddLabel(text, x, y, S(114));
            return l;
        }

        private Label AddLabel(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = false;
            l.Location = new Point(x, y);
            l.Size = new Size(w, S(20));
            l.BackColor = Color.Transparent;
            Controls.Add(l);
            return l;
        }

        private TextBox AddText(string text, int x, int y, int w, int h)
        {
            TextBox t = new TextBox();
            t.Text = text ?? "";
            t.Location = new Point(x, y);
            t.Size = new Size(w, h);
            t.Font = _font;
            Controls.Add(t);
            return t;
        }

        private Button MakeButton(string text, int x, int y, int w)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, S(30));
            b.Font = _font;
            b.FlatStyle = FlatStyle.System;
            Controls.Add(b);
            return b;
        }

        private void SetStatus(string text, Color color)
        {
            _lblStatus.Text = text;
            _lblStatus.ForeColor = color;
        }

        private void OnSave(object sender, EventArgs e)
        {
            string hk = _txtHotkey.Text.Trim().ToLowerInvariant();
            uint mods, vk;
            if (!HotkeyManager.Parse(hk, out mods, out vk))
            {
                MessageBox.Show(this, "热键格式无效。示例：ctrl+alt+e、ctrl+shift+j、alt+f9", "设置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtHotkey.Focus();
                return;
            }
            int timeout;
            if (!int.TryParse(_txtTimeout.Text.Trim(), out timeout) || timeout < 5 || timeout > 120)
            {
                MessageBox.Show(this, "超时请填 5–120 之间的整数（秒）。", "设置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtTimeout.Focus();
                return;
            }
            string url = _txtBaseUrl.Text.Trim();
            if (url.Length == 0 || !(url.StartsWith("http://") || url.StartsWith("https://")))
            {
                MessageBox.Show(this, "Base URL 需以 http:// 或 https:// 开头。", "设置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtBaseUrl.Focus();
                return;
            }
            string model = _txtModel.Text.Trim();
            if (model.Length == 0)
            {
                MessageBox.Show(this, "模型名不能为空。", "设置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtModel.Focus();
                return;
            }
            string[] arr = _txtProcs.Text.Split(new char[] { ',', ';', ' ', '，', '；' }, StringSplitOptions.RemoveEmptyEntries);
            if (arr.Length == 0) arr = new string[] { "weixin.exe", "wechat.exe" };

            string key = _txtKey.Text.Trim();
            if (key.Length > 0)
            {
                if (!AppConfig.SaveSecret(key))
                {
                    MessageBox.Show(this, "保存 API Key 失败，请检查磁盘权限。", "设置", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            if (!AutoStart.SetEnabled(_chkAutoStart.Checked))
            {
                MessageBox.Show(this, "设置开机自启失败，请检查当前用户的启动项权限。", "设置", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _cfg.base_url = url.TrimEnd('/');
            _cfg.model = model;
            _cfg.hotkey = hk;
            _cfg.timeout_seconds = timeout;
            _cfg.only_wechat = _chkOnlyWechat.Checked;
            _cfg.allowed_processes = arr;
            _cfg.save_history = _chkSaveHistory.Checked;
            _cfg.Save();

            Action saved = Saved;
            if (saved != null) saved();
            Close();
        }

        private void OnTest(object sender, EventArgs e)
        {
            if (_testing) return;
            string key = _txtKey.Text.Trim();
            if (key.Length == 0) key = AppConfig.ResolveApiKey();
            if (string.IsNullOrEmpty(key))
            {
                SetStatus("请先填写 API Key。", Color.Firebrick);
                _txtKey.Focus();
                return;
            }
            AppConfig tmp = _cfg.Clone();
            string url = _txtBaseUrl.Text.Trim();
            if (url.Length > 0) tmp.base_url = url.TrimEnd('/');
            string model = _txtModel.Text.Trim();
            if (model.Length > 0) tmp.model = model;
            int timeout;
            if (int.TryParse(_txtTimeout.Text.Trim(), out timeout) && timeout >= 5 && timeout <= 120) tmp.timeout_seconds = timeout;

            _testing = true;
            _btnTest.Enabled = false;
            SetStatus("正在测试连接…", Color.DimGray);
            DeepSeekClient.StartTest(tmp, key, null, delegate(ChatResult res)
            {
                try
                {
                    if (IsDisposed) return;
                    BeginInvoke((Action)delegate
                    {
                        _testing = false;
                        if (IsDisposed) return;
                        _btnTest.Enabled = true;
                        if (res.Success)
                        {
                            string text = (res.Content ?? "").Trim().Replace("\r", " ").Replace("\n", " ");
                            if (text.Length > 60) text = text.Substring(0, 60) + "…";
                            SetStatus("连接成功 · 耗时 " + res.LatencyMs + "ms · 返回：" + text, Color.FromArgb(0, 120, 60));
                        }
                        else
                        {
                            SetStatus("连接失败：" + (res.ErrorMessage ?? "未知错误"), Color.Firebrick);
                        }
                    });
                }
                catch { }
            });
        }

        private void OnOpenDir(object sender, EventArgs e)
        {
            try
            {
                Directory.CreateDirectory(AppConfig.DataDir);
                Process.Start("explorer.exe", "\"" + AppConfig.DataDir + "\"");
            }
            catch (Exception ex)
            {
                SetStatus("打开目录失败：" + ex.Message, Color.Firebrick);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_font != null) _font.Dispose();
                if (_smallFont != null) _smallFont.Dispose();
                if (_hintFont != null) _hintFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}