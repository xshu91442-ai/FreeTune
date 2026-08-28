// =============================================================================
// FreeTune 音频格式转换器 — 主窗体（C# 5，.NET Framework 4.x，csc 直接编译）
// QQ音乐(QMC)/酷狗(KGM/VPR)/网易云(NCM) 加密音频 → MP3/FLAC/WAV 等
// 完全免费 · 绿色便携 · 无广告 · 本地处理不联网
// =============================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using FreeTune;

namespace FreeTuneApp
{
    public sealed class MainForm : Form
    {
        // ---------------- 格式定义 ----------------
        private sealed class FormatDef
        {
            public string Ext;
            public bool Lossless;
            public string[] ArgsTemplate; // {B} = bitrate 占位
        }

        private static Dictionary<string, FormatDef> BuildFormats()
        {
            var d = new Dictionary<string, FormatDef>();
            d["MP3"]  = new FormatDef { Ext = ".mp3",  Lossless = false, ArgsTemplate = new string[] { "-c:a", "libmp3lame", "-b:a", "{B}k", "-id3v2_version", "3" } };
            d["FLAC"] = new FormatDef { Ext = ".flac", Lossless = true,  ArgsTemplate = new string[] { "-c:a", "flac" } };
            d["WAV"]  = new FormatDef { Ext = ".wav",  Lossless = true,  ArgsTemplate = new string[] { "-c:a", "pcm_s16le" } };
            d["AAC"]  = new FormatDef { Ext = ".aac",  Lossless = false, ArgsTemplate = new string[] { "-c:a", "aac", "-b:a", "{B}k" } };
            d["M4A"]  = new FormatDef { Ext = ".m4a",  Lossless = false, ArgsTemplate = new string[] { "-c:a", "aac", "-b:a", "{B}k" } };
            d["OGG"]  = new FormatDef { Ext = ".ogg",  Lossless = false, ArgsTemplate = new string[] { "-c:a", "vorbis", "-strict", "-2", "-ac", "2", "-b:a", "{B}k" } };
            d["Opus"] = new FormatDef { Ext = ".opus", Lossless = false, ArgsTemplate = new string[] { "-c:a", "opus", "-strict", "-2", "-b:a", "{B}k" } };
            d["WMA"]  = new FormatDef { Ext = ".wma",  Lossless = false, ArgsTemplate = new string[] { "-c:a", "wmav2", "-b:a", "{B}k" } };
            d["ALAC"] = new FormatDef { Ext = ".m4a",  Lossless = true,  ArgsTemplate = new string[] { "-c:a", "alac" } };
            return d;
        }
        private static readonly string[] BitrateItems = new string[] { "自动", "128 kbps", "160 kbps", "192 kbps", "256 kbps", "320 kbps" };
        private static readonly string[] InputExts = new string[] {
            ".mp3",".flac",".wav",".wave",".m4a",".aac",".ogg",".oga",".opus",".wma",
            ".ape",".wv",".aiff",".aif",".amr",".mka",".ac3",".eac3",".dts",".mp2",".alac",
            ".ncm",".qmc0",".qmc3",".qmcflac",".qmc2",".qmcogg",".tkm",".mflac",".mflac0",
            ".mgg",".mgg0",".kgm",".vpr",
            ".mp4",".m4v",".avi",".mkv",".mov",".wmv",".flv",".webm",".ts",".m2ts",".mts",
            ".mpg",".mpeg",".vob",".3gp",".rmvb",".rm",".ogv",".f4v",".divx"
        };
        private static readonly HashSet<string> VideoExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            ".mp4",".m4v",".avi",".mkv",".mov",".wmv",".flv",".webm",".ts",".m2ts",".mts",
            ".mpg",".mpeg",".vob",".3gp",".rmvb",".rm",".ogv",".f4v",".divx"
        };

        // ---------------- ffmpeg ----------------
        public static string FfmpegPath;
        public const string AppTitle = "FreeTune 音频格式转换器";
        public const string AppVersion = "v1.0.0";

        // ---------------- 控件 ----------------
        private RadioButton rbFile, rbDir, rbOutSrc, rbOutCustom;
        private TextBox txtPath, txtOut;
        private Button btnBrowse, btnOutBrowse, btnConvert, btnStop, btnPlay, btnOpenOut, btnClear;
        private CheckBox chkSubdir, chkOverwrite;
        private ComboBox cmbFormat, cmbBitrate;
        private Label lblStatus, lblSummary, lblSize, lblDisclaimer;
        private ProgressBar progress;
        private ListView list;
        private System.Windows.Forms.Timer uiTimer;

        // ---------------- 任务状态 ----------------
        private sealed class FileState
        {
            public string Name; public long Size; public string Status = "等待中";
            public int Pct = -1; public string Elapsed = ""; public string Tooltip = "";
            public string InPath; public string OutPath; public int Version = 1;
        }
        private readonly object stateLock = new object();
        private volatile bool jobRunning = false;
        private volatile bool jobCancel = false;
        private List<FileState> fileStates = new List<FileState>();
        private int[] renderedVersion = null;
        private int totalFiles, doneCount, okCount, failCount, skipCount;
        private string jobStatus = "";
        private string lastOutDir = null;
        private Process currentProc = null;
        private Thread worker = null;

        // =====================================================================
        public MainForm()
        {
            Text = AppTitle + " " + AppVersion + "（完全免费）";
            ClientSize = new Size(780, 660);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);

            BuildUi();
            WireEvents();

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 150;
            uiTimer.Tick += delegate { RenderTick(); };
            uiTimer.Start();
        }

        // =====================================================================
        private void BuildUi()
        {
            rbFile = new RadioButton { Text = "文件", Location = new Point(16, 14), AutoSize = true, Checked = true };
            rbDir  = new RadioButton { Text = "目录", Location = new Point(80, 14), AutoSize = true };

            var lblPath = new Label { Text = "文件 / 目录路径（可以直接拖入）：", Location = new Point(16, 42), AutoSize = true };

            txtPath = new TextBox { Location = new Point(16, 62), Size = new Size(590, 23), AllowDrop = true };

            btnBrowse = new Button { Text = "浏览…", Location = new Point(614, 60), Size = new Size(90, 28) };

            chkSubdir = new CheckBox { Text = "扫描子目录", Location = new Point(16, 92), AutoSize = true, Enabled = false };
            chkOverwrite = new CheckBox { Text = "转换后覆盖原文件", Location = new Point(130, 92), AutoSize = true };

            var lblFmt = new Label { Text = "输出格式：", Location = new Point(16, 122), AutoSize = true };
            cmbFormat = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(84, 118), Size = new Size(100, 23) };
            foreach (string k in BuildFormats().Keys) cmbFormat.Items.Add(k);
            cmbFormat.SelectedIndex = 0;

            var lblBr = new Label { Text = "码率：", Location = new Point(200, 122), AutoSize = true };
            cmbBitrate = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(246, 118), Size = new Size(110, 23) };
            foreach (string b in BitrateItems) cmbBitrate.Items.Add(b);
            cmbBitrate.SelectedIndex = 3;

            var grpOut = new GroupBox { Text = "输出目录", Location = new Point(16, 150), Size = new Size(688, 62) };
            rbOutSrc    = new RadioButton { Text = "源文件所在目录", Location = new Point(12, 24), AutoSize = true, Checked = true };
            rbOutCustom = new RadioButton { Text = "指定目录：", Location = new Point(150, 24), AutoSize = true };
            txtOut      = new TextBox { Location = new Point(240, 22), Size = new Size(330, 23), Enabled = false };
            btnOutBrowse = new Button { Text = "浏览…", Location = new Point(578, 20), Size = new Size(90, 26), Enabled = false };
            grpOut.Controls.Add(rbOutSrc);
            grpOut.Controls.Add(rbOutCustom);
            grpOut.Controls.Add(txtOut);
            grpOut.Controls.Add(btnOutBrowse);

            btnConvert = new Button { Text = "开 始 转 换", Location = new Point(16, 224), Size = new Size(200, 36) };
            btnConvert.Font = new Font(Font.FontFamily, 10F, FontStyle.Bold);

            btnStop = new Button { Text = "停止", Location = new Point(226, 224), Size = new Size(90, 36), Enabled = false };

            lblStatus = new Label { Text = "状态：就绪", Location = new Point(16, 272), AutoSize = true };

            progress = new ProgressBar { Location = new Point(16, 296), Size = new Size(688, 18) };

            lblSummary = new Label { Text = "共 0 个文件", Location = new Point(16, 320), AutoSize = true };
            lblSize    = new Label { Text = "文件总大小：0 B", Location = new Point(560, 320), AutoSize = true };

            list = new ListView();
            list.View = View.Details;
            list.FullRowSelect = true;
            list.GridLines = true;
            list.MultiSelect = false;
            list.HideSelection = false;
            list.Location = new Point(16, 346);
            list.Size = new Size(688, 210);
            list.Columns.Add("文件名", 320);
            list.Columns.Add("大小", 95);
            list.Columns.Add("状态", 170);
            list.Columns.Add("用时", 90);

            btnPlay = new Button { Text = "▶ 播放", Location = new Point(16, 570), Size = new Size(90, 30) };
            btnOpenOut = new Button { Text = "打开输出目录", Location = new Point(112, 570), Size = new Size(120, 30) };
            btnClear = new Button { Text = "清除列表", Location = new Point(240, 570), Size = new Size(100, 30) };

            var lnkAbout = new LinkLabel { Text = "关于…", Location = new Point(660, 575), AutoSize = true };

            lblDisclaimer = new Label {
                Text = "本软件完全免费，仅供个人学习与合法用途，请遵守音频文件提供平台的服务条款；禁止用于商业或违法用途，作者对使用本软件造成的任何后果不承担任何责任。内置 FFmpeg 引擎（GPL 许可，版权所有 FFmpeg 项目）。",
                Location = new Point(16, 612), Size = new Size(688, 30),
                ForeColor = Color.Gray, Font = new Font(Font.FontFamily, 8F)
            };

            Controls.Add(rbFile); Controls.Add(rbDir); Controls.Add(lblPath); Controls.Add(txtPath);
            Controls.Add(btnBrowse); Controls.Add(chkSubdir); Controls.Add(chkOverwrite);
            Controls.Add(lblFmt); Controls.Add(cmbFormat); Controls.Add(lblBr); Controls.Add(cmbBitrate);
            Controls.Add(grpOut); Controls.Add(btnConvert); Controls.Add(btnStop);
            Controls.Add(lblStatus); Controls.Add(progress); Controls.Add(lblSummary); Controls.Add(lblSize);
            Controls.Add(list); Controls.Add(btnPlay); Controls.Add(btnOpenOut); Controls.Add(btnClear); Controls.Add(lnkAbout);
            Controls.Add(lblDisclaimer);

            lnkAbout.LinkClicked += delegate { ShowAbout(); };
        }

        // =====================================================================
        private void WireEvents()
        {
            rbFile.CheckedChanged += delegate { chkSubdir.Enabled = false; };
            rbDir.CheckedChanged  += delegate { chkSubdir.Enabled = true; };
            rbOutSrc.CheckedChanged += delegate { txtOut.Enabled = false; btnOutBrowse.Enabled = false; };
            rbOutCustom.CheckedChanged += delegate { txtOut.Enabled = true; btnOutBrowse.Enabled = true; };

            btnBrowse.Click += delegate
            {
                if (rbFile.Checked)
                {
                    var ofd = new OpenFileDialog();
                    ofd.Multiselect = true;
                    ofd.Title = "选择音视频文件（可多选）";
                    ofd.Filter = "音视频文件|*.mp3;*.flac;*.wav;*.m4a;*.aac;*.ogg;*.opus;*.wma;*.ncm;*.qmc0;*.qmc3;*.qmcflac;*.qmc2;*.mflac;*.mgg;*.tkm;*.kgm;*.vpr;*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm;*.ts;*.mpg;*.mpeg;*.rmvb|所有文件|*.*";
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                        txtPath.Text = string.Join(";", ofd.FileNames);
                }
                else
                {
                    var fbd = new FolderBrowserDialog();
                    fbd.Description = "选择包含音频文件的文件夹";
                    if (fbd.ShowDialog(this) == DialogResult.OK)
                        txtPath.Text = fbd.SelectedPath;
                }
            };

            btnOutBrowse.Click += delegate
            {
                var fbd = new FolderBrowserDialog();
                fbd.Description = "选择输出文件夹";
                if (fbd.ShowDialog(this) == DialogResult.OK)
                    txtOut.Text = fbd.SelectedPath;
            };

            txtPath.DragEnter += delegate(object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                    e.Effect = DragDropEffects.Copy;
            };
            txtPath.DragDrop += delegate(object s, DragEventArgs e)
            {
                string[] paths = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (paths == null || paths.Length == 0) return;
                bool hasDir = false;
                foreach (string p in paths)
                    if (Directory.Exists(p)) { hasDir = true; break; }
                if (hasDir)
                {
                    rbDir.Checked = true;
                    foreach (string p in paths)
                        if (Directory.Exists(p)) { txtPath.Text = p; break; }
                }
                else
                {
                    rbFile.Checked = true;
                    txtPath.Text = string.Join(";", paths);
                }
            };

            btnConvert.Click += delegate
            {
                if (jobRunning) return;
                string pathText = txtPath.Text.Trim();
                if (pathText.Length == 0)
                {
                    MessageBox.Show(this, "请先选择文件或目录，或直接把文件拖入路径框。", AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                bool outCustom = rbOutCustom.Checked;
                string outDir = txtOut.Text.Trim();
                if (outCustom && outDir.Length == 0)
                {
                    MessageBox.Show(this, "请选择输出目录。", AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                var cfg = new JobConfig();
                cfg.PathText = pathText;
                cfg.DirMode = rbDir.Checked;
                cfg.Subdir = chkSubdir.Checked;
                cfg.FormatName = (string)cmbFormat.SelectedItem;
                cfg.BitrateKbps = ParseBitrate((string)cmbBitrate.SelectedItem);
                cfg.Overwrite = chkOverwrite.Checked;
                cfg.OutCustom = outCustom;
                cfg.OutDir = outDir;
                StartJob(cfg);
            };

            btnStop.Click += delegate
            {
                jobCancel = true;
                lock (stateLock) { if (currentProc != null) { try { currentProc.Kill(); } catch { } } }
                lblStatus.Text = "状态：正在取消…";
            };

            btnPlay.Click += delegate
            {
                if (list.SelectedItems.Count == 0)
                {
                    MessageBox.Show(this, "请先在列表中选择一个已转换的文件。", AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                FileState st = (FileState)list.SelectedItems[0].Tag;
                string target = st.OutPath != null ? st.OutPath : st.InPath;
                if (!File.Exists(target))
                {
                    MessageBox.Show(this, "文件不存在：" + target, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try { Process.Start(target); }
                catch { }
            };

            btnOpenOut.Click += delegate
            {
                string dir = null;
                if (list.SelectedItems.Count > 0)
                {
                    FileState st = (FileState)list.SelectedItems[0].Tag;
                    if (st.OutPath != null) dir = Path.GetDirectoryName(st.OutPath);
                }
                if (dir == null) dir = lastOutDir;
                if (dir == null && txtPath.Text.Length > 0)
                {
                    string first = txtPath.Text.Split(';')[0].Trim().Trim('"');
                    if (File.Exists(first)) dir = Path.GetDirectoryName(first);
                    else if (Directory.Exists(first)) dir = first;
                }
                if (dir != null && Directory.Exists(dir))
                {
                    try { Process.Start("explorer.exe", dir); } catch { }
                }
            };

            btnClear.Click += delegate
            {
                if (jobRunning) return;
                lock (stateLock)
                {
                    fileStates = new List<FileState>();
                    renderedVersion = null;
                    totalFiles = 0; doneCount = 0; okCount = 0; failCount = 0; skipCount = 0;
                    jobStatus = "就绪";
                    lastOutDir = null;
                }
                list.Items.Clear();
                lblStatus.Text = "状态：就绪";
                lblSummary.Text = "共 0 个文件";
                lblSize.Text = "文件总大小：0 B";
                progress.Value = 0;
            };

            FormClosing += delegate
            {
                jobCancel = true;
                lock (stateLock) { if (currentProc != null) { try { currentProc.Kill(); } catch { } } }
            };
        }

        // =====================================================================
        private sealed class JobConfig
        {
            public string PathText; public bool DirMode; public bool Subdir;
            public string FormatName; public int BitrateKbps; public bool Overwrite;
            public bool OutCustom; public string OutDir;
        }

        private static int ParseBitrate(string text)
        {
            var m = System.Text.RegularExpressions.Regex.Match(text, @"(\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        // =====================================================================
        private void StartJob(JobConfig cfg)
        {
            lock (stateLock)
            {
                jobRunning = true;
                jobCancel = false;
                totalFiles = 0; doneCount = 0; okCount = 0; failCount = 0; skipCount = 0;
                jobStatus = "正在初始化…";
                fileStates = new List<FileState>();
                renderedVersion = null;
                lastOutDir = null;
            }
            list.Items.Clear();
            lblStatus.Text = "状态：正在初始化…";
            lblSummary.Text = "共 0 个文件";
            progress.Value = 0;
            btnConvert.Enabled = false;
            btnStop.Enabled = true;
            btnClear.Enabled = false;

            worker = new Thread(delegate() { RunJob(cfg); });
            worker.IsBackground = true;
            worker.Start();
        }

        // ---------------- 后台任务 ----------------
        private void RunJob(JobConfig cfg)
        {
            try
            {
                string[] files = CollectFiles(cfg.PathText, cfg.DirMode, cfg.Subdir);
                if (files == null || files.Length == 0)
                {
                    SetStatus("没有找到可转换的音频文件");
                    return;
                }
                FormatDef fmt;
                if (!formatsMap.TryGetValue(cfg.FormatName, out fmt)) { SetStatus("未知的输出格式"); return; }

                // 过滤无需转换的文件（普通音频且已是目标格式：如 MP3→MP3 直接跳过，不显示在列表）
                int skipNoConvert = 0;
                var filtered = new List<string>();
                foreach (string f in files)
                {
                    string fext = Path.GetExtension(f).ToLowerInvariant();
                    if (GetInputKind(f) == "plain" && fext == fmt.Ext) skipNoConvert++;
                    else filtered.Add(f);
                }
                files = filtered.ToArray();
                lock (stateLock) { skipCount = skipNoConvert; }
                if (files.Length == 0)
                {
                    SetStatus("没有找到需要转换的文件（所选文件已是目标格式）");
                    return;
                }

                var states = new List<FileState>();
                long totalSize = 0;
                foreach (string f in files)
                {
                    var st = new FileState();
                    st.Name = Path.GetFileName(f);
                    st.InPath = f;
                    try { st.Size = new FileInfo(f).Length; } catch { st.Size = 0; }
                    totalSize += st.Size;
                    states.Add(st);
                }
                lock (stateLock)
                {
                    fileStates = states;
                    totalFiles = states.Count;
                    jobStatus = "正在转换…";
                }

                for (int i = 0; i < files.Length; i++)
                {
                    if (jobCancel) break;
                    FileState st = states[i];

                    // 输出目录：指定目录优先；否则源文件目录
                    // （勾选“转换后覆盖原文件”时同样尊重指定目录，覆盖只负责删除原文件）
                    string outDir = cfg.OutCustom ? cfg.OutDir : Path.GetDirectoryName(files[i]);
                    try { if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir); } catch { }
                    string outPath = ResolveOutputPath(files[i], outDir, fmt.Ext);
                    st.OutPath = outPath;

                    st.Status = "转换中…"; st.Pct = 0; st.Version++;

                    var sw = Stopwatch.StartNew();
                    ConvertResult r = ConvertOne(files[i], outPath, fmt, cfg.BitrateKbps, st);
                    sw.Stop();

                    if (r.Success)
                    {
                        // 覆盖原文件：删除原文件，转换结果（正确扩展名）保留在输出目录
                        if (cfg.Overwrite)
                        {
                            try
                            {
                                if (File.Exists(files[i])) File.Delete(files[i]);
                            }
                            catch (Exception ex)
                            {
                                st.Tooltip = "删除原文件失败（转换结果已生成）：" + ex.Message;
                            }
                            st.OutPath = outPath;
                        }
                        st.Status = "完成";
                        st.Elapsed = sw.Elapsed.TotalSeconds.ToString("0.0") + "s";
                        lock (stateLock) { okCount++; lastOutDir = outDir; }
                    }
                    else
                    {
                        st.Status = "失败";
                        st.Tooltip = r.Reason;
                        lock (stateLock) { failCount++; }
                    }
                    lock (stateLock) { doneCount++; }
                    st.Version++;
                    SetStatus("正在转换 (" + (i + 1) + "/" + files.Length + ")");
                }

                // 完成后状态栏恢复初始“就绪”（汇总信息保留在下方标签）
                SetStatus("就绪");
            }
            catch (Exception ex)
            {
                SetStatus("发生错误：" + ex.Message);
            }
            finally
            {
                jobRunning = false;
            }
        }

        private static Dictionary<string, FormatDef> formatsMap = BuildFormats();

        // ---------------- 转换单个文件 ----------------
        private sealed class ConvertResult { public bool Success; public string Reason; }

        private ConvertResult ConvertOne(string input, string output, FormatDef fmt, int bitrate, FileState st)
        {
            var r = new ConvertResult();
            string tmpBase = Path.Combine(Path.GetTempPath(), "ftwork_" + Guid.NewGuid().ToString("N"));
            try
            {
                string kind = GetInputKind(input);
                string srcFile = input;
                string srcExt = Path.GetExtension(input).ToLowerInvariant();
                NcmMeta ncmMeta = null;
                string coverFile = null;

                if (kind == "ncm")
                {
                    st.Status = "解密 NCM…";
                    NcmMeta meta = MusicUnlock.NcmDecrypt(input, tmpBase);
                    if (meta.Error.Length > 0) { r.Reason = meta.Error; return r; }
                    ncmMeta = meta;
                    srcFile = FindDecrypted(tmpBase);
                    if (srcFile == null) { r.Reason = "NCM 解密后未生成音频文件"; return r; }
                    srcExt = Path.GetExtension(srcFile).ToLowerInvariant();
                    if (meta.Cover != null && meta.Cover.Length > 0)
                    {
                        coverFile = tmpBase + "_cover.jpg";
                        try { File.WriteAllBytes(coverFile, meta.Cover); } catch { coverFile = null; }
                    }
                }
                else if (kind == "qmc")
                {
                    st.Status = "解密 QQ 音乐…";
                    string err = MusicUnlock.QmcDecrypt(input, tmpBase);
                    if (err != null) { r.Reason = err; return r; }
                    srcFile = FindDecrypted(tmpBase);
                    if (srcFile == null) { r.Reason = "QMC 解密后未生成音频文件"; return r; }
                    srcExt = Path.GetExtension(srcFile).ToLowerInvariant();
                }
                else if (kind == "kgm")
                {
                    st.Status = "解密酷狗音乐…";
                    string err = MusicUnlock.KgmDecrypt(input, tmpBase);
                    if (err != null) { r.Reason = err; return r; }
                    srcFile = FindDecrypted(tmpBase);
                    if (srcFile == null) { r.Reason = "KGM 解密后未生成音频文件"; return r; }
                    srcExt = Path.GetExtension(srcFile).ToLowerInvariant();
                }

                // 输出文件已存在：直接覆盖重新转换
                if (File.Exists(output)) { try { File.Delete(output); } catch { } }

                bool needsTags = (kind == "ncm" && (ncmMeta.Title.Length > 0 || ncmMeta.Artist.Length > 0 || ncmMeta.Album.Length > 0 || (ncmMeta.Cover != null && ncmMeta.Cover.Length > 0)));
                bool targetLossless = fmt.Lossless;

                // 快路径：同格式复制
                if (srcExt == fmt.Ext && !needsTags && (targetLossless || bitrate <= 0))
                {
                    try { File.Copy(srcFile, output, true); r.Success = true; return r; }
                    catch (Exception ex) { r.Reason = ex.Message; return r; }
                }

                // 编码参数
                string[] codecArgs;
                if (fmt.Lossless)
                    codecArgs = fmt.ArgsTemplate;
                else if (bitrate <= 0)
                    codecArgs = ReplacePlaceholder(fmt.ArgsTemplate, "192");
                else
                    codecArgs = ReplacePlaceholder(fmt.ArgsTemplate, bitrate.ToString());

                st.Status = "正在转换为 " + fmt.Ext.TrimStart('.') + "…";

                string cmdline = BuildFfmpegCommand(srcFile, output, codecArgs, ncmMeta, coverFile);
                string progFile = Path.Combine(Path.GetTempPath(), "ftprog_" + Guid.NewGuid().ToString("N") + ".prog");
                cmdline = cmdline.Replace("%PROG%", QuoteArg(progFile));

                ProcessStartInfo psi = new ProcessStartInfo(FfmpegPath, cmdline);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardError = true;
                psi.StandardErrorEncoding = Encoding.UTF8;
                Process p;
                try { p = Process.Start(psi); }
                catch (Exception ex) { r.Reason = "无法启动 ffmpeg：" + ex.Message; LogError(r.Reason); return r; }
                lock (stateLock) { currentProc = p; }

                // 异步读取 stderr（避免管道填满阻塞 ffmpeg，同时保留错误信息）
                var errSb = new StringBuilder();
                p.ErrorDataReceived += delegate(object s2, System.Diagnostics.DataReceivedEventArgs e2)
                {
                    if (!string.IsNullOrEmpty(e2.Data))
                    {
                        lock (errSb) { errSb.AppendLine(e2.Data); }
                    }
                };
                p.BeginErrorReadLine();

                // 轮询进度
                long lastUs = 0;
                double duration = ProbeDuration(srcFile);
                while (!p.HasExited)
                {
                    try
                    {
                        if (File.Exists(progFile))
                        {
                            string[] lines = File.ReadAllLines(progFile);
                            foreach (string ln in lines)
                                if (ln.StartsWith("out_time_us="))
                                {
                                    long v;
                                    if (long.TryParse(ln.Substring(12), out v)) lastUs = v;
                                }
                        }
                    }
                    catch { }
                    if (duration > 0 && lastUs > 0)
                    {
                        int pct = (int)Math.Min(99, lastUs / (duration * 1000000.0) * 100);
                        if (pct > st.Pct) { st.Pct = pct; st.Version++; }
                    }
                    Thread.Sleep(150);
                }
                p.WaitForExit();
                lock (stateLock) { currentProc = null; }

                string stderrText = "";
                lock (errSb) { stderrText = errSb.ToString(); }

                if (!File.Exists(output))
                {
                    // 翻译“无音频流”类错误（GIF 动画/无声视频没有声音）
                    if (stderrText.IndexOf("matches no streams", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        stderrText.IndexOf("does not contain any stream", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        stderrText.IndexOf("has no audio", StringComparison.OrdinalIgnoreCase) >= 0)
                        r.Reason = "该文件不包含音频流（如 GIF 动画、无声视频），无法提取音频";
                    else
                    {
                        if (stderrText.Length > 300) stderrText = stderrText.Substring(0, 300) + "…";
                        r.Reason = stderrText.Trim().Length > 0 ? stderrText.Trim() : "转换失败（未生成输出文件）";
                    }
                    LogError(r.Reason);
                    return r;
                }
                r.Success = true;
                return r;
            }
            catch (Exception ex)
            {
                r.Reason = ex.Message;
                LogError(ex.ToString());
                return r;
            }
            finally
            {
                try
                {
                    string[] junk = Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(tmpBase) + ".*");
                    foreach (string j in junk) { try { File.Delete(j); } catch { } }
                }
                catch { }
            }
        }

        private static string[] ReplacePlaceholder(string[] tmpl, string bitrate)
        {
            var res = new string[tmpl.Length];
            for (int i = 0; i < tmpl.Length; i++)
                res[i] = tmpl[i].Replace("{B}", bitrate);
            return res;
        }

        // ---------------- ffmpeg 命令构建 ----------------
        private static string QuoteArg(string s)
        {
            if (s.IndexOf(' ') < 0 && s.IndexOf('"') < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        private string BuildFfmpegCommand(string input, string output, string[] codecArgs, NcmMeta ncmMeta, string coverFile)
        {
            var sb = new StringBuilder();
            sb.Append("-hide_banner -y -nostats -loglevel error");
            sb.Append(" -progress %PROG%");
            sb.Append(" -i ").Append(QuoteArg(input));

            string outExt = Path.GetExtension(output).ToLowerInvariant();
            string inExt = Path.GetExtension(input).ToLowerInvariant();
            bool isVideoInput = VideoExts.Contains(inExt);
            bool coverOk = (outExt == ".mp3" || outExt == ".flac") && !isVideoInput;
            bool hasNcmCover = coverFile != null && File.Exists(coverFile);

            if (hasNcmCover)
            {
                sb.Append(" -i ").Append(QuoteArg(coverFile));
                sb.Append(" -map 0:a -map 1:v -c:v copy");
            }
            else if (coverOk)
            {
                // 音频输入（可能带 APIC 封面）：保留封面图
                sb.Append(" -map 0:a -map 0:v? -c:v copy");
            }
            else
            {
                // 视频输入：仅提取音频，丢弃视频流
                sb.Append(" -map 0:a -vn");
            }

            foreach (string c in codecArgs) sb.Append(' ').Append(c);

            if (ncmMeta != null)
            {
                if (ncmMeta.Title.Length > 0)  sb.Append(" -metadata ").Append(QuoteArg("title=" + ncmMeta.Title));
                if (ncmMeta.Artist.Length > 0) sb.Append(" -metadata ").Append(QuoteArg("artist=" + ncmMeta.Artist));
                if (ncmMeta.Album.Length > 0)  sb.Append(" -metadata ").Append(QuoteArg("album=" + ncmMeta.Album));
            }

            sb.Append(" -map_metadata 0");
            if (outExt == ".mp3") sb.Append(" -id3v2_version 3");
            sb.Append(' ').Append(QuoteArg(output));
            return sb.ToString();
        }

        // ---------------- 工具 ----------------
        private static string GetInputKind(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".ncm") return "ncm";
            if (ext == ".qmc0" || ext == ".qmc3" || ext == ".qmcflac" || ext == ".qmc2" || ext == ".qmcogg" ||
                ext == ".tkm" || ext == ".mflac" || ext == ".mflac0" || ext == ".mgg" || ext == ".mgg0") return "qmc";
            if (ext == ".kgm" || ext == ".vpr") return "kgm";
            return "plain";
        }

        private static string FindDecrypted(string tmpBase)
        {
            string[] exts = { ".flac", ".mp3", ".ogg", ".m4a", ".wav", ".wma", ".bin" };
            foreach (string e in exts)
            {
                string f = tmpBase + e;
                if (File.Exists(f)) return f;
            }
            return null;
        }

        private static string ResolveOutputPath(string input, string outDir, string ext)
        {
            string baseName = Path.GetFileNameWithoutExtension(input);
            string outPath = Path.Combine(outDir, baseName + ext);
            if (string.Equals(outPath, input, StringComparison.OrdinalIgnoreCase))
                outPath = Path.Combine(outDir, baseName + "_converted" + ext);
            return outPath;
        }

        private string[] CollectFiles(string pathText, bool dirMode, bool subdir)
        {
            var result = new List<string>();
            if (dirMode)
            {
                string dir = pathText.Trim().Trim('"');
                if (!Directory.Exists(dir)) return null;
                SearchOption opt = subdir ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                foreach (string f in Directory.EnumerateFiles(dir, "*.*", opt))
                {
                    string e = Path.GetExtension(f).ToLowerInvariant();
                    if (Array.IndexOf(InputExts, e) >= 0) result.Add(f);
                }
            }
            else
            {
                foreach (string part in pathText.Split(';'))
                {
                    string p = part.Trim().Trim('"');
                    if (p.Length == 0) continue;
                    if (Directory.Exists(p))
                    {
                        foreach (string f in Directory.EnumerateFiles(p, "*.*", SearchOption.AllDirectories))
                        {
                            string e = Path.GetExtension(f).ToLowerInvariant();
                            if (Array.IndexOf(InputExts, e) >= 0) result.Add(f);
                        }
                    }
                    else if (File.Exists(p)) result.Add(p);
                }
            }
            return result.ToArray();
        }

        private double ProbeDuration(string input)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(FfmpegPath, "-hide_banner -i " + QuoteArg(input));
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardError = true;
                psi.StandardErrorEncoding = Encoding.UTF8;
                Process p = Process.Start(psi);
                string text = p.StandardError.ReadToEnd();
                p.WaitForExit(10000);
                var m = System.Text.RegularExpressions.Regex.Match(text, @"Duration:\s*(\d+):(\d+):(\d+)\.(\d+)");
                if (m.Success)
                {
                    int sec = int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 + int.Parse(m.Groups[3].Value);
                    double frac = double.Parse("0." + m.Groups[4].Value);
                    return sec + frac;
                }
            }
            catch { }
            return 0;
        }

        // ---------------- 状态更新 ----------------
        private static void LogError(string message)
        {
            try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "freetune_last_error.txt"), message); } catch { }
        }

        private void SetStatus(string s)
        {
            lock (stateLock) { jobStatus = s; }
        }

        private void RenderTick()
        {
            lock (stateLock)
            {
                // 状态与列表渲染与运行状态解耦（任务结束后也要渲染最终结果）
                lblStatus.Text = "状态：" + jobStatus;
                if (totalFiles > 0)
                    lblSummary.Text = "共 " + totalFiles + " 个文件 · 成功 " + okCount + " · 失败 " + failCount + " · 无需转换 " + skipCount;
                else
                    lblSummary.Text = "共 " + totalFiles + " 个文件 · 无需转换 " + skipCount;

                if (fileStates != null && fileStates.Count > 0)
                {
                    if (renderedVersion == null || renderedVersion.Length != fileStates.Count)
                    {
                        renderedVersion = new int[fileStates.Count];
                        for (int k = 0; k < fileStates.Count; k++) renderedVersion[k] = -1;
                        list.BeginUpdate();
                        try
                        {
                            list.Items.Clear();
                            long totalSize = 0;
                            for (int k = 0; k < fileStates.Count; k++)
                            {
                                FileState fs = fileStates[k];
                                totalSize += fs.Size;
                                var lvi = new ListViewItem(fs.Name);
                                lvi.SubItems.Add(FormatSize(fs.Size));
                                lvi.SubItems.Add(fs.Status);
                                lvi.SubItems.Add(fs.Elapsed);
                                lvi.Tag = fs;
                                ApplyStatusColor(lvi);
                                list.Items.Add(lvi);
                                renderedVersion[k] = fs.Version;
                            }
                            lblSize.Text = "文件总大小：" + FormatSize(totalSize);
                        }
                        finally { list.EndUpdate(); }
                    }
                    else
                    {
                        long totalSize = 0;
                        list.BeginUpdate();
                        try
                        {
                            for (int k = 0; k < fileStates.Count && k < list.Items.Count; k++)
                            {
                                FileState fs = fileStates[k];
                                totalSize += fs.Size;
                                if (renderedVersion[k] != fs.Version)
                                {
                                    ListViewItem lvi = list.Items[k];
                                    lvi.SubItems[2].Text = fs.Status;
                                    lvi.SubItems[3].Text = fs.Elapsed;
                                    lvi.ToolTipText = fs.Tooltip;
                                    lvi.Tag = fs;
                                    ApplyStatusColor(lvi);
                                    renderedVersion[k] = fs.Version;
                                }
                            }
                            lblSize.Text = "文件总大小：" + FormatSize(totalSize);
                        }
                        finally { list.EndUpdate(); }
                    }

                    // 转换中：按已完成文件数推进进度条（完成后由收尾逻辑归零）
                    if (jobRunning && totalFiles > 0 && doneCount > 0)
                    {
                        int pct = (int)((doneCount / (double)totalFiles) * 100);
                        progress.Value = Math.Min(99, pct);
                    }
                }

                // 任务结束收尾：恢复按钮，进度条恢复初始（归零）
                if (!jobRunning && !btnConvert.Enabled)
                {
                    btnConvert.Enabled = true;
                    btnStop.Enabled = false;
                    btnClear.Enabled = true;
                    progress.Value = 0;
                }
            }
        }

        private static void ApplyStatusColor(ListViewItem lvi)
        {
            if (lvi.SubItems[2].Text.StartsWith("完成")) lvi.SubItems[2].ForeColor = Color.Green;
            else if (lvi.SubItems[2].Text.StartsWith("失败")) lvi.SubItems[2].ForeColor = Color.Red;
            else if (lvi.SubItems[2].Text.Contains("跳过")) lvi.SubItems[2].ForeColor = Color.Gray;
            else if (lvi.SubItems[2].Text.StartsWith("转换中")) lvi.SubItems[2].ForeColor = Color.DarkOrange;
            else lvi.SubItems[2].ForeColor = SystemColors.WindowText;
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1L << 30) return (bytes / 1073741824.0).ToString("0.00") + " GiB";
            if (bytes >= 1L << 20) return (bytes / 1048576.0).ToString("0.00") + " MiB";
            if (bytes >= 1L << 10) return (bytes / 1024.0).ToString("0.0") + " KiB";
            return bytes + " B";
        }

        // ---------------- 关于 ----------------
        private void ShowAbout()
        {
            var dlg = new Form();
            dlg.Text = "关于 FreeTune";
            dlg.Size = new Size(500, 430);
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.ShowInTaskbar = false;
            dlg.Font = Font;

            var title = new Label();
            title.Text = AppTitle + "  " + AppVersion;
            title.Font = new Font(dlg.Font.FontFamily, 14F, FontStyle.Bold);
            title.Location = new Point(16, 14);
            title.AutoSize = true;

            var body = new Label();
            body.Text = "FreeTune 是一个完全免费的音频格式转换工具：\r\n" +
                "· 无广告、无水印、无会员、无使用次数限制\r\n" +
                "· 支持 QQ音乐（qmc0/qmc3/qmcflac/mflac/mgg 等）、\r\n" +
                "  酷狗（kgm/vpr）、网易云（ncm）加密格式转 MP3\r\n" +
                "· 视频提取音频：MP4/MKV/AVI/MOV/WMV/FLV/WebM 等\r\n" +
                "· 也支持普通音频批量转换：MP3/FLAC/WAV/AAC/M4A/OGG/Opus/WMA/ALAC\r\n" +
                "· 支持单个文件、整个文件夹（含子目录）与拖拽操作\r\n" +
                "· 转换与解密均在本地完成，不联网、不上传任何文件\r\n\r\n" +
                "界面风格参考 NCMDumpGUI。\r\n" +
                "解密算法依据公开逆向工程资料自研实现，参考：\r\n" +
                "unlock-music / MusicDecrypto(AGPL-3.0) / qmcdump / ncmdump(MIT)\r\n" +
                "转换引擎内置 FFmpeg（GPL，版权所有 FFmpeg 项目，https://ffmpeg.org）\r\n\r\n" +
                "免责声明：\r\n" +
                "本软件仅供个人学习与合法用途，请遵守音频文件提供平台的服务条款；\r\n" +
                "禁止用于商业或违法用途，作者对使用本软件造成的任何后果不承担任何责任。";
            body.Location = new Point(16, 50);
            body.Size = new Size(460, 310);
            body.AutoSize = false;

            var btnOk = new Button();
            btnOk.Text = "确定";
            btnOk.Size = new Size(80, 28);
            btnOk.Location = new Point(396, 368);
            btnOk.DialogResult = DialogResult.OK;
            dlg.AcceptButton = btnOk;

            dlg.Controls.Add(title);
            dlg.Controls.Add(body);
            dlg.Controls.Add(btnOk);
            dlg.ShowDialog(this);
        }
    }
}
