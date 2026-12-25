using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace WeChatCoach
{
    /// <summary>托盘图标、菜单、热键触发后的完整流程（取词 → DeepSeek → 自动替换 → 讲解浮层）。</summary>
    public class TrayApplicationContext : ApplicationContext
    {
        private readonly AppConfig _cfg;
        private readonly NotifyIcon _tray;
        private readonly HotkeyManager _hotkeys;
        private readonly Control _invoker;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _menuPause;
        private SettingsForm _settings;
        private HistoryForm _history;
        private WordbookForm _wordbook;
        private ToastForm _loading;
        private CoachOverlay _overlay;
        private ChatRequest _currentRequest;
        private KeyboardDoubleTapWatcher _keyboardWatcher;
        private TranslateOverlay _translateOverlay;
        private ToastForm _translateLoading;
        private ChatRequest _translateRequest;
        private readonly object _translateLock = new object();
        private int _translateSeq;
        private volatile bool _paused;
        private volatile bool _busy;
        private string _startupHotkeyError;
        private string _activeHotkey; // 当前真正注册成功的主热键（新热键冲突时回退到它）

        public TrayApplicationContext(string[] args)
        {
            _cfg = AppConfig.Load();
            if (!File.Exists(AppConfig.ConfigPath)) _cfg.Save(); // 首次运行落一份可读的默认配置
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WECHAT_COACH_DATA_DIR")))
            {
                try { AutoStart.RepairPathIfEnabled(); } catch (Exception ex) { AppLog.Error("autostart repair failed", ex); }
            }
            try { WordbookStore.BackfillFromHistoryIfNew(); } catch (Exception ex) { AppLog.Error("wordbook backfill failed", ex); }

            _invoker = new Control();
            IntPtr force = _invoker.Handle; // 只用来做 UI 线程封送（BeginInvoke）

            _hotkeys = new HotkeyManager();
            _hotkeys.MainPressed += OnHotkeyPressed;
            _hotkeys.QuitPressed += OnQuitHotkey;

            _keyboardWatcher = new KeyboardDoubleTapWatcher();
            _keyboardWatcher.DoubleCtrlPressed += OnDoubleCtrl;
            _keyboardWatcher.Install();

            _menu = new ContextMenuStrip();
            ToolStripMenuItem miSettings = new ToolStripMenuItem("设置");
            miSettings.Click += delegate { ShowSettings(null); };
            ToolStripMenuItem miHistory = new ToolStripMenuItem("历史与统计");
            miHistory.Click += delegate { ShowHistory(); };
            ToolStripMenuItem miWordbook = new ToolStripMenuItem("单词本");
            miWordbook.Click += delegate { ShowWordbook(); };
            _menuPause = new ToolStripMenuItem("暂停热键与划词");
            _menuPause.Click += delegate { TogglePause(); };
            ToolStripMenuItem miExit = new ToolStripMenuItem("退出");
            miExit.Click += delegate { ExitApp(); };
            _menu.Items.Add(miSettings);
            _menu.Items.Add(miHistory);
            _menu.Items.Add(miWordbook);
            _menu.Items.Add(_menuPause);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(miExit);

            _tray = new NotifyIcon();
            _tray.Icon = LoadAppIcon();
            _tray.Text = "微信英文助手";
            _tray.ContextMenuStrip = _menu;
            _tray.Visible = true;
            _tray.DoubleClick += delegate { ShowSettings(null); };

            ReloadHotkeys(false);
            AppLog.Info("started; hotkey=" + _cfg.hotkey + (_startupHotkeyError != null ? "; hotkey_error=" + _startupHotkeyError : ""));

            bool argsSettings = false;
            bool argsHistory = false;
            bool argsWordbook = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--settings", StringComparison.OrdinalIgnoreCase)) argsSettings = true;
                    if (string.Equals(a, "--history", StringComparison.OrdinalIgnoreCase) || string.Equals(a, "--stats", StringComparison.OrdinalIgnoreCase)) argsHistory = true;
                    if (string.Equals(a, "--wordbook", StringComparison.OrdinalIgnoreCase)) argsWordbook = true;
                }
            }
            if (argsHistory) Post(delegate { ShowHistory(); });
            if (argsWordbook) Post(delegate { ShowWordbook(); });
            bool noKey = string.IsNullOrEmpty(AppConfig.ResolveApiKey());
            if (argsSettings || noKey || _startupHotkeyError != null)
            {
                string hint;
                if (_startupHotkeyError != null)
                    hint = _startupHotkeyError + "。请在下方更换热键（示例：ctrl+shift+j），然后保存。";
                else if (noKey)
                    hint = "首次使用：只需粘贴 DeepSeek API Key，其余保持默认，点“保存”即可。";
                else
                    hint = null;
                Post(delegate { ShowSettings(hint); });
            }

            Thread listener = new Thread(ShowListenerLoop);
            listener.IsBackground = true;
            listener.Start();
        }

        // ---------------- 基础设施 ----------------

        private void Post(Action action)
        {
            try { _invoker.BeginInvoke(action); } catch { }
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("WeChatCoach.app.ico"))
                {
                    if (s != null)
                    {
                        byte[] buf = new byte[s.Length];
                        int read = 0;
                        while (read < buf.Length)
                        {
                            int n = s.Read(buf, read, buf.Length - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        return new Icon(new MemoryStream(buf));
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("load icon failed", ex);
            }
            return SystemIcons.Application;
        }

        private void ShowListenerLoop()
        {
            try
            {
                EventWaitHandle ev = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\WeChatEnglishCoach.Show");
                while (true)
                {
                    ev.WaitOne();
                    Post(delegate { ShowSettings("微信英文助手已在托盘中运行。"); });
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("show listener failed", ex);
            }
        }

        private void ReloadHotkeys(bool reportErrors)
        {
            string err;
            if (!_hotkeys.RegisterMain(_cfg.hotkey, out err))
            {
                string failed = _cfg.hotkey;
                // 备选：优先回到当前真正在用的热键（设置窗口里改坏了）；首次启动则尝试默认 ctrl+alt+e
                string candidate = _activeHotkey;
                if (string.IsNullOrEmpty(candidate) && !string.Equals(failed, "ctrl+alt+e", StringComparison.OrdinalIgnoreCase))
                    candidate = "ctrl+alt+e";
                string revertErr;
                if (!string.IsNullOrEmpty(candidate)
                    && !string.Equals(candidate, failed, StringComparison.OrdinalIgnoreCase)
                    && _hotkeys.RegisterMain(candidate, out revertErr))
                {
                    // 新热键被占用：保留/改用能用的那个，不把用户留在“没有热键”的状态
                    bool startupFallback = string.IsNullOrEmpty(_activeHotkey);
                    _cfg.hotkey = candidate;
                    _cfg.Save();
                    _startupHotkeyError = null;
                    _activeHotkey = candidate;
                    AppLog.Info("hotkey not registered, fell back; failed=" + failed + " kept=" + candidate);
                    if (reportErrors)
                        MessageBox.Show("热键 " + failed + " 可能被其他程序占用，已" + (startupFallback ? "改用 " : "保留原来的 ") + candidate + "。\n想换别的组合，重新打开设置改一个再保存即可（例如 ctrl+shift+j）。", "微信英文助手", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    else
                        ShowToast("热键 " + failed + " 被占用，已改用 " + candidate);
                }
                else
                {
                    _startupHotkeyError = err;
                    AppLog.Error(err, null);
                    if (reportErrors) MessageBox.Show(err, "微信英文助手", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            else
            {
                _startupHotkeyError = null;
                _activeHotkey = _cfg.hotkey;
            }
            string qerr;
            if (!_hotkeys.RegisterQuit(_cfg.quit_hotkey, out qerr))
            {
                // 退出热键是可选便利项（托盘菜单也有退出），失败只记 INFO，不打扰用户
                AppLog.Info("quit hotkey not registered: " + qerr);
            }
        }

        // ---------------- 热键流程 ----------------

        private void OnHotkeyPressed()
        {
            if (_paused) return;
            if (_busy)
            {
                ChatRequest r = _currentRequest;
                if (r != null) r.Cancel();
                return;
            }
            _busy = true;
            ThreadPool.QueueUserWorkItem(delegate { RunFlow(); });
        }

        private static bool IsAllowedProcess(string procName, AppConfig cfg)
        {
            if (string.IsNullOrEmpty(procName)) return false;
            string p = procName.Trim().ToLowerInvariant();
            if (cfg.allowed_processes == null) return false;
            for (int i = 0; i < cfg.allowed_processes.Length; i++)
            {
                string a = cfg.allowed_processes[i];
                if (string.IsNullOrEmpty(a)) continue;
                string x = a.Trim().ToLowerInvariant();
                if (x == p) return true;
                if (!x.EndsWith(".exe") && (x + ".exe") == p) return true;
            }
            return false;
        }

        private void RunFlow()
        {
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                AppConfig cfg = _cfg;
                string apiKey = AppConfig.ResolveApiKey();
                if (string.IsNullOrEmpty(apiKey))
                {
                    ShowToast("未配置 API Key，请在托盘中打开设置");
                    return;
                }

                CaptureTarget target = TextCapture.WaitAndGetTarget(800);
                if (target == null)
                {
                    AppLog.Info("hotkey: modifiers still down, skipped");
                    return;
                }

                if (cfg.only_wechat && !IsAllowedProcess(target.ProcessName, cfg))
                {
                    ShowToast("当前不是微信窗口，未检查");
                    return;
                }

                CaptureResult cap = TextCapture.CopyFromTarget(target, true, 700);
                if (!cap.Ok || cap.Text == null || cap.Text.Trim().Length == 0)
                {
                    AppLog.Info("capture failed; proc=" + target.ProcessName + " ms=" + cap.TotalMs + " escRetry=" + cap.UsedEscRetry);
                    ShowToast("没有读到文字，请确认光标在微信输入框里");
                    return;
                }

                string original = cap.Text.Trim();
                AppLog.Info("capture ok; proc=" + target.ProcessName + " chars=" + original.Length + " copyMs=" + cap.ClipWaitMs
                    + " escRetry=" + cap.UsedEscRetry + " modsWaitMs=" + target.ModsWaitMs);
                if (original.Length > cfg.max_chars)
                {
                    ShowToast("文字过长（" + original.Length + " 字，上限 " + cfg.max_chars + " 字），未检查");
                    return;
                }

                Post(ShowLoadingOnUi);

                ChatRequest req = new ChatRequest();
                _currentRequest = req;
                ChatResult res = null;
                ManualResetEvent done = new ManualResetEvent(false);
                DeepSeekClient.StartCheck(cfg, apiKey, original, req, delegate(ChatResult rr) { res = rr; done.Set(); });
                done.WaitOne();
                _currentRequest = null;
                Post(HideLoadingOnUi);

                if (res == null)
                {
                    ShowToast("检查失败：没有收到结果");
                    return;
                }
                if (res.Cancelled)
                {
                    AppLog.Info("request cancelled");
                    return;
                }
                if (!res.Success)
                {
                    AppLog.Info("deepseek failed; latency_ms=" + res.LatencyMs + " status=" + res.HttpStatus + " err=" + res.ErrorMessage);
                    ShowToast(res.ErrorMessage ?? "检查失败，请稍后重试");
                    return;
                }

                string verr;
                Suggestion sug = ResponseValidator.ValidateAndNormalize(res.Content, original, out verr);
                if (sug == null)
                {
                    AppLog.Info("validator rejected; latency_ms=" + res.LatencyMs + " reason=" + verr);
                    ShowToast(verr ?? "模型返回异常，未替换");
                    return;
                }
                AppLog.Info("deepseek ok; latency_ms=" + res.LatencyMs + " correct=" + sug.is_correct
                    + " edits=" + (sug.edits == null ? 0 : sug.edits.Count));

                if (sug.is_correct)
                {
                    ShowOverlay(sug, false, null);
                    return;
                }

                // 单词级错误自动收进单词本（与是否保存历史无关），并在浮层底部提示
                string ts = DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz");
                List<WordEntry> learned = WordbookStore.AddFromEdits(original, sug.edits, ts);
                List<string> learnedLabels = new List<string>();
                for (int i = 0; i < learned.Count; i++)
                    learnedLabels.Add(learned[i].wrong + " → " + learned[i].correct);
                if (learned.Count > 0) AppLog.Info("wordbook updated; words=" + learned.Count);

                ReplaceResult rep = TextCapture.Replace(target.Hwnd, sug.corrected, cap.OldClipText, cap.OldClipHadText);
                int totalMs = (int)sw.ElapsedMilliseconds;
                if (rep.Ok)
                {
                    AppLog.Info("replace ok; total_ms=" + totalMs + " replace_ms=" + rep.ReplaceMs);
                    if (cfg.save_history) AppendHistory(target.ProcessName, original, sug, res.LatencyMs, "replace", ts);
                    ShowOverlay(sug, true, learnedLabels);
                    return;
                }
                if (rep.ClipboardLeftCorrected)
                {
                    AppLog.Info("focus failed; clipboard left corrected; replace_ms=" + rep.ReplaceMs);
                    if (cfg.save_history) AppendHistory(target.ProcessName, original, sug, res.LatencyMs, "copied", ts);
                    ShowToast("焦点没切回去，修正结果已复制，请手动 Ctrl+V");
                    return;
                }
                AppLog.Info("replace failed; reason=" + rep.Error);
                ShowToast("替换失败：剪贴板被占用，请重试；原文未改动");
            }
            catch (Exception ex)
            {
                AppLog.Error("flow exception", ex);
                ShowToast("出错了：" + ex.Message);
            }
            finally
            {
                _currentRequest = null;
                _busy = false;
            }
        }

        private void AppendHistory(string app, string original, Suggestion sug, int latencyMs, string action, string ts)
        {
            try
            {
                HistoryEntry e = new HistoryEntry();
                e.ts = ts;
                e.original = original;
                e.corrected = sug.corrected;
                e.is_correct = sug.is_correct;
                e.summary_zh = sug.summary_zh;
                e.edits = sug.edits;
                e.alternatives = sug.alternatives;
                e.action = action;
                e.model = _cfg.model;
                e.latency_ms = latencyMs;
                e.app = app;
                HistoryStore.Append(e);
            }
            catch (Exception ex)
            {
                AppLog.Error("history build failed", ex);
            }
        }

        // ---------------- 划词翻译（选中文字后双击 Ctrl；全局生效，只翻译不改原文） ----------------

        private void OnDoubleCtrl()
        {
            if (_paused) return;
            NativeMethods.POINT np;
            NativeMethods.GetCursorPos(out np);
            RunTranslateFlow(new Point(np.X, np.Y));
        }

        private void RunTranslateFlow(Point anchor)
        {
            try
            {
                AppConfig cfg = _cfg;
                // 等修饰键松开（双击 Ctrl 时 Ctrl 已松开，其余修饰键按着的话先等等，避免 Ctrl+C 打架）
                if (!TextCapture.WaitModifiersReleased(600))
                {
                    AppLog.Info("translate: modifiers still down, skipped");
                    return;
                }
                IntPtr hwnd = NativeMethods.GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return;
                string proc = TextCapture.GetProcessName(hwnd);
                // 全局生效（不再受 only_wechat / allowed_processes 限制）；只避开本程序自己的窗口
                if (string.Equals(proc, "wechatcoach.exe", StringComparison.OrdinalIgnoreCase)) return;

                // 只复制当前选区（不按 Ctrl+A）
                CaptureResult cap = TextCapture.CopySelection(600);
                string text = cap.Ok && cap.Text != null ? cap.Text.Trim() : "";
                if (text.Length == 0)
                {
                    AppLog.Info("translate: no selection; proc=" + proc + " ms=" + cap.TotalMs);
                    ShowToast("没有读到选中的文字");
                    return;
                }
                if (text.Length > Translator.MaxChars)
                {
                    ShowToast("选中的文字太长（" + text.Length + " 字，上限 " + Translator.MaxChars + " 字），未翻译");
                    return;
                }
                TranslateDirection dir = Translator.Detect(text);
                if (dir == TranslateDirection.None) return; // 纯数字/符号，静默忽略
                bool toEnglish = dir == TranslateDirection.ToEnglish;
                AppLog.Info("translate capture ok; proc=" + proc + " chars=" + text.Length + " dir=" + (toEnglish ? "zh2en" : "en2zh") + " copyMs=" + cap.ClipWaitMs);

                string apiKey = AppConfig.ResolveApiKey();
                if (string.IsNullOrEmpty(apiKey))
                {
                    ShowToast("未配置 API Key，请在托盘中打开设置");
                    return;
                }

                int seq;
                lock (_translateLock)
                {
                    _translateSeq++;
                    seq = _translateSeq;
                    ChatRequest old = _translateRequest;
                    if (old != null) old.Cancel(); // 新的划词接管，旧请求作废
                }

                Post(ShowTranslateLoadingOnUi);

                ChatRequest req = new ChatRequest();
                lock (_translateLock) { _translateRequest = req; }
                ChatResult res = null;
                ManualResetEvent done = new ManualResetEvent(false);
                DeepSeekClient.StartTranslate(cfg, apiKey, text, toEnglish, req, delegate(ChatResult rr) { res = rr; done.Set(); });
                done.WaitOne();
                lock (_translateLock) { if (_translateRequest == req) _translateRequest = null; }
                bool stale;
                lock (_translateLock) { stale = seq != _translateSeq; }
                if (stale) return; // 已有更新的划词请求，提示由新请求负责
                Post(HideTranslateLoadingOnUi);

                if (res == null)
                {
                    ShowToast("翻译失败：没有收到结果");
                    return;
                }
                if (res.Cancelled)
                {
                    AppLog.Info("translate cancelled");
                    return;
                }
                if (!res.Success)
                {
                    AppLog.Info("translate failed; latency_ms=" + res.LatencyMs + " status=" + res.HttpStatus + " err=" + res.ErrorMessage);
                    ShowToast(res.ErrorMessage ?? "翻译失败，请稍后重试");
                    return;
                }
                string translated = Translator.Normalize(res.Content);
                if (translated.Length == 0)
                {
                    ShowToast("翻译结果为空");
                    return;
                }
                AppLog.Info("translate ok; latency_ms=" + res.LatencyMs + " chars=" + translated.Length);
                Post(delegate { ShowTranslateOverlayOnUi(text, translated, dir, anchor); });
            }
            catch (Exception ex)
            {
                AppLog.Error("translate flow exception", ex);
                ShowToast("翻译出错：" + ex.Message);
            }
        }

        // ---------------- UI（全部在 UI 线程） ----------------

        private void ShowLoadingOnUi()
        {
            try
            {
                if (_loading != null)
                {
                    try { _loading.Close(); } catch { }
                    _loading = null;
                }
                _loading = ToastForm.ShowText("正在检查英文…", 0);
            }
            catch (Exception ex)
            {
                AppLog.Error("show loading failed", ex);
            }
        }

        private void HideLoadingOnUi()
        {
            try
            {
                if (_loading != null)
                {
                    _loading.Close();
                    _loading = null;
                }
            }
            catch { }
        }

        private void ShowTranslateLoadingOnUi()
        {
            try
            {
                if (_translateLoading != null)
                {
                    try { _translateLoading.Close(); } catch { }
                    _translateLoading = null;
                }
                _translateLoading = ToastForm.ShowText("正在翻译…", 0);
            }
            catch (Exception ex)
            {
                AppLog.Error("show translate loading failed", ex);
            }
        }

        private void HideTranslateLoadingOnUi()
        {
            try
            {
                if (_translateLoading != null)
                {
                    _translateLoading.Close();
                    _translateLoading = null;
                }
            }
            catch { }
        }

        private void ShowTranslateOverlayOnUi(string original, string translated, TranslateDirection dir, Point anchor)
        {
            try
            {
                if (_translateOverlay != null && !_translateOverlay.IsDisposed)
                {
                    try { _translateOverlay.Close(); } catch { }
                }
                TranslateOverlay f = new TranslateOverlay(original, translated, dir, anchor);
                _translateOverlay = f;
                f.Show();
            }
            catch (Exception ex)
            {
                AppLog.Error("show translate overlay failed", ex);
            }
        }

        private void ShowToast(string text)
        {
            Post(delegate
            {
                try { ToastForm.ShowText(text, 2500); } catch { }
            });
        }

        private void ShowOverlay(Suggestion sug, bool replaced, List<string> learnedWords)
        {
            NativeMethods.POINT pt;
            NativeMethods.GetCursorPos(out pt);
            Point anchor = new Point(pt.X, pt.Y);
            Post(delegate
            {
                try
                {
                    if (_overlay != null && !_overlay.IsDisposed)
                    {
                        try { _overlay.Close(); } catch { }
                    }
                    CoachOverlay f = new CoachOverlay(sug, replaced, anchor, learnedWords);
                    _overlay = f;
                    f.Show();
                }
                catch (Exception ex)
                {
                    AppLog.Error("show overlay failed", ex);
                }
            });
        }

        private void ShowSettings(string hint)
        {
            try
            {
                if (_settings != null && !_settings.IsDisposed)
                {
                    _settings.Activate();
                    _settings.BringToFront();
                    return;
                }
                SettingsForm f = new SettingsForm(_cfg, hint);
                _settings = f;
                f.Saved += delegate { ReloadHotkeys(true); };
                f.FormClosed += delegate { if (_settings == f) _settings = null; };
                f.Show();
                f.Activate();
            }
            catch (Exception ex)
            {
                AppLog.Error("show settings failed", ex);
            }
        }

        private void ShowHistory()
        {
            try
            {
                if (_history != null && !_history.IsDisposed)
                {
                    _history.RefreshData();
                    _history.Activate();
                    return;
                }
                HistoryForm f = new HistoryForm(_cfg);
                _history = f;
                f.FormClosed += delegate { if (_history == f) _history = null; };
                f.Show();
                f.Activate();
            }
            catch (Exception ex)
            {
                AppLog.Error("show history failed", ex);
            }
        }

        private void ShowWordbook()
        {
            try
            {
                if (_wordbook != null && !_wordbook.IsDisposed)
                {
                    _wordbook.RefreshData();
                    _wordbook.Activate();
                    return;
                }
                WordbookForm f = new WordbookForm(_cfg);
                _wordbook = f;
                f.FormClosed += delegate { if (_wordbook == f) _wordbook = null; };
                f.Show();
                f.Activate();
            }
            catch (Exception ex)
            {
                AppLog.Error("show wordbook failed", ex);
            }
        }

        private void TogglePause()
        {
            _paused = !_paused;
            _menuPause.Checked = _paused;
            _menuPause.Text = _paused ? "恢复热键与划词" : "暂停热键与划词";
            AppLog.Info("paused=" + _paused);
            ShowToast(_paused ? "热键与划词翻译已暂停，托盘菜单可恢复" : "热键与划词翻译已恢复");
        }

        private void OnQuitHotkey()
        {
            AppLog.Info("quit hotkey");
            ExitApp();
        }

        private void ExitApp()
        {
            try { _tray.Visible = false; _tray.Dispose(); } catch { }
            try { _hotkeys.UnregisterAll(); } catch { }
            try { if (_keyboardWatcher != null) _keyboardWatcher.Uninstall(); } catch { }
            try
            {
                ChatRequest r = _translateRequest;
                if (r != null) r.Cancel();
            }
            catch { }
            AppLog.Info("exit");
            ExitThread();
        }
    }
}