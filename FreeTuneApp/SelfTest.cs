// FreeTune 自检（--test 模式用）：写日志到 %TEMP%\freetune_selftest.txt
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using FreeTune;

namespace FreeTuneApp
{
    internal static class SelfTest
    {
        public static int Run()
        {
            string logPath = Path.Combine(Path.GetTempPath(), "freetune_selftest.txt");
            var sb = new StringBuilder();
            int code = 0;
            try
            {
                sb.AppendLine("=== FreeTune self-test ===");
                sb.AppendLine("ffmpeg: " + (File.Exists(MainForm.FfmpegPath) ? "OK" : "MISSING"));
                if (!File.Exists(MainForm.FfmpegPath)) return 1;

                // 1) 生成测试 WAV
                string tmp = Path.Combine(Path.GetTempPath(), "fttest_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tmp);
                try
                {
                    int sr = 44100, samples = sr * 2;
                    byte[] data = new byte[samples * 2 + 44];
                    BitConverter.GetBytes((int)0x46464952).CopyTo(data, 0);
                    BitConverter.GetBytes((int)(samples * 2 + 36)).CopyTo(data, 4);
                    BitConverter.GetBytes((int)0x45564157).CopyTo(data, 8);
                    BitConverter.GetBytes((int)0x20746D66).CopyTo(data, 12);
                    BitConverter.GetBytes((int)16).CopyTo(data, 16);
                    BitConverter.GetBytes((short)1).CopyTo(data, 20);
                    BitConverter.GetBytes((short)1).CopyTo(data, 22);
                    BitConverter.GetBytes((int)sr).CopyTo(data, 24);
                    BitConverter.GetBytes((int)(sr * 2)).CopyTo(data, 28);
                    BitConverter.GetBytes((short)2).CopyTo(data, 32);
                    BitConverter.GetBytes((short)16).CopyTo(data, 34);
                    BitConverter.GetBytes((int)0x61746164).CopyTo(data, 36);
                    BitConverter.GetBytes((int)(samples * 2)).CopyTo(data, 40);
                    int i = 44;
                    for (int n = 0; n < samples; n++)
                    {
                        short v = (short)(32767 * 0.3 * Math.Sin(2 * Math.PI * 440 * n / sr));
                        byte[] b = BitConverter.GetBytes(v);
                        data[i] = b[0]; data[i + 1] = b[1]; i += 2;
                    }
                    string wav = Path.Combine(tmp, "test.wav");
                    File.WriteAllBytes(wav, data);
                    sb.AppendLine("[1/2] WAV generate OK");

                    // 2) wav -> mp3 / flac
                    bool allOk = true;
                    foreach (string ext in new string[] { ".mp3", ".flac" })
                    {
                        string outp = Path.Combine(tmp, "out" + ext);
                        string ffargs = "-hide_banner -y -loglevel error -i " + Q(Path.GetFullPath(wav)) +
                                        (ext == ".mp3" ? " -c:a libmp3lame -b:a 192k -id3v2_version 3 " : " -c:a flac ") +
                                        Q(Path.GetFullPath(outp));
                        ProcessStartInfo psi = new ProcessStartInfo(MainForm.FfmpegPath, ffargs);
                        psi.UseShellExecute = false;
                        psi.CreateNoWindow = true;
                        psi.RedirectStandardError = true;
                        psi.StandardErrorEncoding = Encoding.UTF8;
                        Process p = Process.Start(psi);
                        string err = p.StandardError.ReadToEnd();
                        p.WaitForExit(30000);
                        bool ok = File.Exists(outp) && new FileInfo(outp).Length > 1000;
                        sb.AppendLine("  " + ext + " -> " + (ok ? "OK" : "FAIL " + err.Trim()));
                        if (!ok) allOk = false;
                    }
                    if (!allOk) code = 1;

                    // 3) QMC 静态掩码往返
                    byte[] audio = new byte[80000];
                    new Random(7).NextBytes(audio);
                    audio[0] = 0x66; audio[1] = 0x4C; audio[2] = 0x61; audio[3] = 0x43;
                    byte[] enc = StaticEnc(audio);
                    byte[] file = new byte[enc.Length + 4];
                    Array.Copy(enc, 0, file, 0, enc.Length);
                    string qf = Path.Combine(tmp, "s.qmcflac");
                    string of = Path.Combine(tmp, "s_out");
                    File.WriteAllBytes(qf, file);
                    string err2 = MusicUnlock.QmcDecrypt(qf, of);
                    bool qok = err2 == null && File.Exists(of + ".flac") && Eq(File.ReadAllBytes(of + ".flac"), audio);
                    sb.AppendLine("[3/4] QMC static round-trip -> " + (qok ? "PASS" : "FAIL " + (err2 ?? "")));
                    if (!qok) code = 1;

                    // 4) NCM 解密（若 exe 同目录有 test.ncm）
                    string ncmSample = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test.ncm");
                    if (File.Exists(ncmSample))
                    {
                        string ncmOut = Path.Combine(tmp, "ncm_out");
                        NcmMeta nmeta = MusicUnlock.NcmDecrypt(ncmSample, ncmOut);
                        bool nok = nmeta.Error.Length == 0 && File.Exists(ncmOut + ".flac") && new FileInfo(ncmOut + ".flac").Length > 1000;
                        sb.AppendLine("[4/4] NCM decrypt -> " + (nok ? "PASS" : "FAIL " + nmeta.Error)
                            + " meta=" + nmeta.Title + "/" + nmeta.Artist + "/" + nmeta.Album
                            + " cover=" + (nmeta.Cover == null ? 0 : nmeta.Cover.Length) + "B");
                        if (!nok) code = 1;
                    }
                    else
                    {
                        sb.AppendLine("[4/4] NCM test skipped (no test.ncm)");
                    }
                }
                finally
                {
                    try { Directory.Delete(tmp, true); } catch { }
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("EXCEPTION: " + ex);
                code = 1;
            }
            sb.AppendLine("exit=" + code);
            try { File.WriteAllText(logPath, sb.ToString(), new UTF8Encoding(true)); } catch { }
            return code;
        }

        private static string Q(string s)
        {
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        private static byte[] StaticEnc(byte[] d)
        {
            byte[] x = (byte[])d.Clone();
            byte[] box = new byte[] {
                0x77,0x48,0x32,0x73,0xDE,0xF2,0xC0,0xC8,0x95,0xEC,0x30,0xB2,0x51,0xC3,0xE1,0xA0,
                0x9E,0xE6,0x9D,0xCF,0xFA,0x7F,0x14,0xD1,0xCE,0xB8,0xDC,0xC3,0x4A,0x67,0x93,0xD6,
                0x28,0xC2,0x91,0x70,0xCA,0x8D,0xA2,0xA4,0xF0,0x08,0x61,0x90,0x7E,0x6F,0xA2,0xE0,
                0xEB,0xAE,0x3E,0xB6,0x67,0xC7,0x92,0xF4,0x91,0xB5,0xF6,0x6C,0x5E,0x84,0x40,0xF7,
                0xF3,0x1B,0x02,0x7F,0xD5,0xAB,0x41,0x89,0x28,0xF4,0x25,0xCC,0x52,0x11,0xAD,0x43,
                0x68,0xA6,0x41,0x8B,0x84,0xB5,0xFF,0x2C,0x92,0x4A,0x26,0xD8,0x47,0x6A,0x7C,0x95,
                0x61,0xCC,0xE6,0xCB,0xBB,0x3F,0x47,0x58,0x89,0x75,0xC3,0x75,0xA1,0xD9,0xAF,0xCC,
                0x08,0x73,0x17,0xDC,0xAA,0x9A,0xA2,0x16,0x41,0xD8,0xA2,0x06,0xC6,0x8B,0xFC,0x66,
                0x34,0x9F,0xCF,0x18,0x23,0xA0,0x0A,0x74,0xE7,0x2B,0x27,0x70,0x92,0xE9,0xAF,0x37,
                0xE6,0x8C,0xA7,0xBC,0x62,0x65,0x9C,0xC2,0x08,0xC9,0x88,0xB3,0xF3,0x43,0xAC,0x74,
                0x2C,0x0F,0xD4,0xAF,0xA1,0xC3,0x01,0x64,0x95,0x4E,0x48,0x9F,0xF4,0x35,0x78,0x95,
                0x7A,0x39,0xD6,0x6A,0xA0,0x6D,0x40,0xE8,0x4F,0xA8,0xEF,0x11,0x1D,0xF3,0x1B,0x3F,
                0x3F,0x07,0xDD,0x6F,0x5B,0x19,0x30,0x19,0xFB,0xEF,0x0E,0x37,0xF0,0x0E,0xCD,0x16,
                0x49,0xFE,0x53,0x47,0x13,0x1A,0xBD,0xA4,0xF1,0x40,0x19,0x60,0x0E,0xED,0x68,0x09,
                0x06,0x5F,0x4D,0xCF,0x3D,0x1A,0xFE,0x20,0x77,0xE4,0xD9,0xDA,0xF9,0xA4,0x2B,0x76,
                0x1C,0x71,0xDB,0x00,0xBC,0xFD,0x0C,0x6C,0xA5,0x47,0xF7,0xF6,0x00,0x79,0x4A,0x11 };
            for (int i = 0; i < x.Length; i++)
            {
                long idx = i;
                if (idx > 0x7FFF) idx %= 0x7FFF;
                x[i] ^= box[(byte)(idx * idx + 0x1B)];
            }
            return x;
        }

        private static bool Eq(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }
}
