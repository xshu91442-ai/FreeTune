// FreeTune 音频格式转换器 — 程序入口
using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace FreeTuneApp
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 确保 ffmpeg 可用（同目录优先，否则从内嵌资源释放）
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                string ff = Path.Combine(dir, "ffmpeg.exe");
                if (!File.Exists(ff))
                {
                    string alt = Path.Combine(Path.GetTempPath(), "FreeTune", "ffmpeg.exe");
                    try { if (!Directory.Exists(Path.GetDirectoryName(alt))) Directory.CreateDirectory(Path.GetDirectoryName(alt)); }
                    catch { alt = Path.Combine(dir, "ffmpeg.exe"); }
                    using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("FreeTune.ffmpeg"))
                    {
                        if (s != null)
                        {
                            using (FileStream fs = File.Create(alt))
                            {
                                byte[] buf = new byte[65536];
                                int n;
                                while ((n = s.Read(buf, 0, buf.Length)) > 0) fs.Write(buf, 0, n);
                            }
                        }
                    }
                    ff = alt;
                }
                if (File.Exists(ff)) MainForm.FfmpegPath = ff;
                else
                {
                    MessageBox.Show("找不到 FFmpeg 引擎（ffmpeg.exe），请重新下载本软件。", MainForm.AppTitle,
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }
            catch { }

            // 命令行自检模式
            if (args.Length > 0 && args[0] == "--test")
            {
                Environment.ExitCode = SelfTest.Run();
                return;
            }

            Application.Run(new MainForm());
        }
    }
}
