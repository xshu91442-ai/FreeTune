# FreeTune

基于 **.NET 8 + WinForms (C#)** 的音频格式转换工具，内置 **FFmpeg** 引擎，可方便地转换常见音频格式，并支持解锁/转换网易云音乐等加密格式（`.ncm` 文件）的音频。

## 功能

- 音频格式转换（依赖内置 FFmpeg）
- 网易云音乐加密格式（`.ncm`）解锁与转换
- 图形界面操作，简单易用
- 纯本地运行，无需联网

## 目录结构

```
FreeTuneApp/      # 主程序源码（.NET 8 WinForms）
  ├─ Program.cs       # 程序入口，启动时确保 ffmpeg 可用，支持命令行自检
  ├─ MainForm.cs      # 主界面逻辑
  ├─ MusicUnlock.cs   # 网易云 .ncm 解锁处理
  ├─ SelfTest.cs      # 命令行自检模式 (--test)
  ├─ app.ico          # 应用图标
  └─ ffmpeg.exe       # 内置的 FFmpeg 引擎
research/         # 开发 / 研究阶段的脚本与测试材料
```

## 编译运行

需要环境：**.NET 8 SDK**（用于从源码编译），或直接运行已编译好的 `FreeTune.exe`。

```bash
# 从源码构建
dotnet build -c Release

# 运行
./FreeTune.exe

# 命令行自检模式
./FreeTune.exe --test
```

## 说明

- 请勿用于任何侵犯版权的内容传播。本工具仅用于本地个人文件的格式转换与学习研究。
- 各文件的具体授权请以仓库内原始内容为准。
