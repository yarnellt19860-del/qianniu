using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace QianniuFoodHelper
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                HandleException("UI线程异常", e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                HandleException("未处理异常", e.ExceptionObject as Exception);
            };

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Global\\QianniuFoodHelper_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("“千牛食品客服助手”已经在运行中了！\n可以按快捷键 Alt + Q 呼出窗口，或在电脑右下角任务栏托盘中找到蓝色“客”字图标。",
                        "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                try
                {
                    Win32Helper.SetProcessDPIAware();
                }
                catch
                {
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
        }

        private static void HandleException(string source, Exception ex)
        {
            try
            {
                string logPath = Path.Combine(PhraseStore.DataDir, "error.log");
                string msg = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}: {2}\r\n\r\n",
                    DateTime.Now, source, ex != null ? ex.ToString() : "Unknown");
                File.AppendAllText(logPath, msg, Encoding.UTF8);
            }
            catch
            {
            }

            if (ex is OutOfMemoryException)
            {
                MessageBox.Show(
                    "检测到当前电脑可用虚拟内存不足，导致界面创建失败。\n\n" +
                    "建议：\n" +
                    "1. 关闭部分不用的网页/软件，或重启一下电脑/资源管理器释放内存；\n" +
                    "2. 然后重新双击打开本软件即可正常使用。",
                    "系统内存不足提示",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            else
            {
                MessageBox.Show(
                    "程序遇到一个小异常：" + (ex != null ? ex.Message : "未知错误") +
                    "\n\n错误详情已保存到 data\\error.log。",
                    "运行提示",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }
    }
}
