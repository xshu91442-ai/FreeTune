# FreeTune 音频格式转换器

基于 **C# + WinForms** 的 Windows 桌面音频处理工具，内置 **FFmpeg** 引擎。它可以**解密主流平台的加密音乐格式**、**从视频中提取音频**，并**批量转换常见音频格式**。完全免费，纯本地运行，无需联网。

---

## 📥 如何获取 / 下载

程序（`FreeTune.exe`）和打包好的安装包（`FreeTune.zip`）已放在 **GitHub Releases（发布页）** 中，直接点下面的链接即可下载：

- 🔗 **Release 发布页：https://github.com/xshu91442-ai/FreeTune/releases/tag/v1.0.2.0**
- 💾 直接下载程序：`https://github.com/xshu91442-ai/FreeTune/releases/download/v1.0.2.0/FreeTune.exe`
- 📦 直接下载打包文件：`https://github.com/xshu91442-ai/FreeTune/releases/download/v1.0.2.0/FreeTune.zip`

> 下载后直接双击 `FreeTune.exe` 即可运行，无需安装。

---

## 功能特性

### 1. 加密音乐解密并转换
一键解锁主流音乐平台加密格式，并转为普通可播放音频：

| 平台 | 支持的输入格式 | 输出 |
| --- | --- | --- |
| **QQ 音乐** | `.qmc0` `.qmc3` `.qmcflac` `.qmc2` `.qmcogg` `.tkm` `.mflac` `.mflac0` `.mgg` `.mgg0` | MP3 / FLAC / WAV 等 |
| **网易云** | `.ncm` | MP3 / FLAC / WAV 等 |
| **酷狗** | `.kgm` `.vpr` | MP3 / FLAC / WAV 等 |

> 网易云 `.ncm` 解密后会**自动保留歌曲的封面图片、标题、歌手、专辑**等标签信息。

### 2. 从视频中提取音频
把视频里的声音提取出来并转成音频：

`.mp4` `.m4v` `.avi` `.mkv` `.mov` `.wmv` `.flv` `.webm` `.ts` `.m2ts` `.mts` 等视频格式 → 自动提取音轨并输出为 MP3 / FLAC / WAV / AAC / M4A / OGG 等。

### 3. 普通音频批量转换
常见音频格式之间任意互转：

`.mp3` `.flac` `.wav` `.m4a` `.aac` `.ogg` `.opus` `.wma` …

### 支持的输出格式
- **MP3**（有损，192k 等码率可调）
- **FLAC**（无损）
- **WAV**（无损）
- **AAC**（有损）
- **M4A**（有损 / 或选择 **ALAC** 无损）
- **OGG**（有损）
- **ALAC**（无损）

### 其他
- **批量转换**：一次可拖入/选择多个文件，带进度显示，随时可停止
- **内置 FFmpeg**：打包了 ffmpeg.exe，无需单独安装
- **命令行自检**：支持 `--test` 参数自动跑一遍功能校验
- 完全免费，仅限个人学习与合法用途

---

## 目录结构

```
FreeTuneApp/           # 主程序源码（C# WinForms）
  ├─ Program.cs        # 程序入口，确保 ffmpeg 可用，支持命令行自检
  ├─ MainForm.cs       # 主界面：格式选择、批量转换、进度与播放
  ├─ MusicUnlock.cs    # QQ/酷狗/网易云 加密格式解密核心
  ├─ SelfTest.cs       # 命令行自检模式 (--test)
  └─ app.ico           # 应用图标
research/              # 开发 / 测试阶段各类脚本与素材
```

> 本仓库仅包含源码。内置的 **ffmpeg.exe** 引擎、编译好的程序（`FreeTune.exe`）与打包文件（`FreeTune.zip`）都在 [Releases 发布页](https://github.com/xshu91442-ai/FreeTune/releases/tag/v1.0.2.0) 提供下载。

---

## 使用说明

1. 双击运行 **`FreeTune.exe`**（无需安装）。
2. 点击「选择文件」加入要处理的音乐/视频（可多选）。
3. 选择**输出格式**（如 MP3 / FLAC / WAV）和**输出目录**。
4. 点击「开始转换」。进度条实时显示，可随时「停止」。

### 命令行自检模式

```bash
FreeTune.exe --test
```

会依次验证 WAV 生成、MP3/FLAC 转换、QMC 解密、NCM 解密（需同目录有 `test.ncm`）等环节。

---

## 免责声明与致谢

- 本工具仅供**学习研究与个人合法的本地文件转换**使用，请勿用于任何侵犯版权的内容传播。
- 核心技术参考与致敬以下开源项目：
  - [unlock-music](https://github.com/unlock-music/unlock-music) / [MusicDecrypto](https://github.com/ix64/unlock-music)（AGPL-3.0）
  - [qmcdump](https://github.com/MegrezZhu/qmcdump)
  - [ncmdump](https://github.com/taurusxin/ncmdump)（MIT）
