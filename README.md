# NCM 音频转换器

[![Release](https://img.shields.io/github/v/release/TXGZ0777/ncm-audio-converter)](https://github.com/TXGZ0777/ncm-audio-converter/releases/latest)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20x64-0078D4)](#系统要求)
[![License](https://img.shields.io/github/license/TXGZ0777/ncm-audio-converter)](LICENSE)

网易云音乐 `.ncm` 音频转换器：把一个或多个 NCM 文件直接拖入窗口，转换为 **MP3（320 kbps）** 或 **WAV（PCM 16-bit）**。输出文件名与原文件保持一致，只替换扩展名。

> [下载最新版](https://github.com/TXGZ0777/ncm-audio-converter/releases/latest) · [完整使用说明](docs/USAGE_zh-CN.md) · [更新日志](CHANGELOG.md)

## 功能

- 支持同时拖入多个 `.ncm` 文件或文件夹，文件夹会自动查找其中的 NCM 文件
- 支持 MP3（320 kbps）和 WAV（PCM 16-bit）两种输出格式
- 输出文件名与原 NCM 一致，只替换扩展名，保留中文、空格、括号和特殊字符
- 原音频为 MP3 时直接无损提取，不重新编码
- 原音频为 FLAC 时转码为 320 kbps MP3，或解码为 PCM 16-bit WAV
- 默认输出到原 NCM 所在文件夹；同名文件默认跳过，可勾选覆盖
- 支持停止任务、逐文件状态、结果提示和打开输出位置
- 支持命令行模式，便于批量处理
- 单文件程序内嵌转码组件，无需安装 Python、Node.js、FFmpeg 或 .NET SDK
- 全程本地处理，不联网、不上传文件

## 下载与使用

从 [Releases](https://github.com/TXGZ0777/ncm-audio-converter/releases/latest) 下载：

| 文件 | 说明 |
| --- | --- |
| `NCM-Audio-Converter.exe` | 单文件程序，约 10.25 MB |
| `NCM-Audio-Converter_v1.0.1.zip` | 程序、使用说明、第三方许可说明 |

1. 双击运行 `NCM-Audio-Converter.exe`
2. 把 `.ncm` 文件或文件夹拖到窗口虚线框，也可以点击虚线框选择文件
3. 选择 `MP3 · 320 kbps` 或 `WAV · PCM 16-bit`
4. 点击“开始转换”

例如：

```text
歌手 - 歌名.ncm        -> 歌手 - 歌名.mp3 / 歌手 - 歌名.wav
A.B [Live] (2026).ncm  -> A.B [Live] (2026).mp3 / A.B [Live] (2026).wav
```

更多说明见 [docs/USAGE_zh-CN.md](docs/USAGE_zh-CN.md)。

## NCM 兼容性

解析器会自动识别以下布局，并通过试解密音频文件头确认正确偏移：

- 旧版 NCM：核心密钥区为 Base64 包裹的 AES 密文，元数据使用 XOR `0x64`，封面后保留 4 字节间隔
- 新版 NCM v2：核心密钥区为直接 AES-128-ECB 密文，元数据使用 XOR `0x63`，封面后直接紧接音频数据
- 不保存 256 字节密钥盒块的早期变体

如果文件损坏、截断或使用尚未支持的加密变体，程序会给出明确的失败原因，并继续处理列表中的其他文件。

## 命令行模式

```powershell
.\NCM-Audio-Converter.exe --cli [--mode mp3|wav] [--output 文件夹] [--overwrite] <文件或文件夹> [...]
```

示例：

```powershell
.\NCM-Audio-Converter.exe --cli --mode mp3 .\music
.\NCM-Audio-Converter.exe --cli --mode wav --output .\converted .\song.ncm
```

- `--mode mp3`：输出 MP3（默认）
- `--mode wav`：输出 PCM 16-bit WAV
- `--output`：指定输出文件夹；默认写到每个 NCM 所在文件夹
- `--overwrite`：覆盖已存在的同名输出；默认跳过

把 NCM 文件直接拖到 `NCM-Audio-Converter.exe` 图标上，会打开界面并自动加入列表。

## 系统要求

- Windows 10 / Windows 11（64 位）
- Windows 自带的 .NET Framework 4.x
- 不需要管理员权限

首次转换时，程序会把内嵌的 FFmpeg 转码组件释放到：

```text
%LOCALAPPDATA%\NcmAudioConverter\ffmpeg-n4.4.3
```

如果该目录不可写，会自动改用系统临时目录。

## 从源码构建

构建需要 Windows、PowerShell，以及 .NET SDK（优先使用 Roslyn 编译器）或 .NET Framework 4.x 自带的 C# 编译器作为后备。仓库已包含构建所需资源。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

输出文件：

```text
outputs\NCM-Audio-Converter.exe
```

项目结构：

```text
src/          C# 源码（WinForms 界面、NCM 解析、解密、转码服务）
assets/       图标、清单、内嵌转码组件、许可文本
docs/         使用说明
licenses/     第三方组件许可原文
build.ps1     一键构建脚本
```

## 验证情况

已使用自生成的合成 NCM 样例完成以下回归测试：

- 旧版 NCM、新版 NCM v2、无密钥盒变体的 MP3 与 WAV 转换
- MP3 原音频直接提取结果与源文件 SHA-256 完全一致
- FLAC 转 320 kbps MP3、FLAC 转 PCM 16-bit WAV
- 中文、空格、括号、`# & '`、表情符号文件名保持原样
- 跳过同名文件、覆盖同名文件、损坏文件错误提示
- 完整 WinForms 界面流程与连续多轮转换

另使用一个真实的新版 NCM v2 文件验证：MP3 提取结果与独立解密参考文件 SHA-256 完全一致；WAV 与 MP3 解码后的 PCM MD5 完全一致；输出可被 FFmpeg 正常解码。

本仓库不包含任何 NCM 音乐、测试音频、用户文件或真实歌曲数据。

## 第三方组件

程序内嵌并使用以下组件完成音频转码：

- FFmpeg `n4.4.3-2-ga54187b7d9`（LGPL-2.1-or-later）
- libmp3lame（LGPL）
- libopenh264（BSD-2-Clause）

详见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 和 `licenses/`。

## 隐私

程序不包含联网逻辑，不上传文件，也不收集遥测数据。所有解析、解密和转码均在本机完成。

## 许可

本程序自身源码采用 [MIT License](LICENSE)。第三方组件遵循各自许可。

## 免责声明

本项目与网易云音乐官方无关，仅用于转换用户自己合法获取的本地音频文件。请遵守当地法律和音乐版权规定，不要使用本工具处理或传播无权使用的音频内容。
