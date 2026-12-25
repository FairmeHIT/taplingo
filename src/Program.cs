using System;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace WeChatCoach
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\WeChatEnglishCoach", out createdNew))
            {
                if (!createdNew)
                {
                    // 第二次启动：通知已在运行实例打开设置窗口，然后退出
                    try
                    {
                        EventWaitHandle ev = null;
                        if (EventWaitHandle.TryOpenExisting("Local\\WeChatEnglishCoach.Show", out ev))
                        {
                            ev.Set();
                            ev.Dispose();
                        }
                    }
                    catch { }
                    return;
                }

                if (args != null)
                {
                    foreach (string a in args)
                    {
                        if (string.Equals(a, "--debug", StringComparison.OrdinalIgnoreCase)) AppLog.DebugMode = true;
                    }
                }

                try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }

                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                {
                    AppLog.Error("ui thread exception", e.Exception);
                    try { ToastForm.ShowText("出错了：" + e.Exception.Message, 3000); } catch { }
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
                {
                    AppLog.Error("unhandled exception", e.ExceptionObject as Exception);
                };

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try
                {
                    Application.Run(new TrayApplicationContext(args));
                }
                catch (Exception ex)
                {
                    AppLog.Error("fatal", ex);
                }
                AppLog.Info("main exit");
                try { mutex.ReleaseMutex(); } catch { }
            }
        }
    }
}