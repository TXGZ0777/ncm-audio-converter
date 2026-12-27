# 第三方组件许可说明

本程序在“音频转码”阶段会把内嵌的 FFmpeg 和 libopenh264 释放到本机临时缓存目录，并以独立进程方式调用。

## FFmpeg

- 版本：`n4.4.3-2-ga54187b7d9`
- 项目主页：<https://ffmpeg.org/>
- 许可：GNU Lesser General Public License (LGPL) version 2.1 or later
- 许可原文：[licenses/LICENSE_ffmpeg.md](licenses/LICENSE_ffmpeg.md)
- 对应源码：<https://ffmpeg.org/releases/ffmpeg-4.4.3.tar.xz>
- 源码仓库：<https://github.com/FFmpeg/FFmpeg>

## libmp3lame（随 FFmpeg 一起提供）

- 许可：GNU Lesser General Public License (LGPL)
- 项目主页：<https://lame.sourceforge.io/>

## libopenh264

- 项目主页：<https://github.com/cisco/openh264>
- 许可：BSD 2-Clause
- 许可原文：[licenses/LICENSE_libopenh264.txt](licenses/LICENSE_libopenh264.txt)

## 本程序自身

本程序自身源码采用 MIT License，仅负责 NCM 文件解析、音频解密、拖放界面和调用上述转码组件。本程序与网易云音乐官方无关，仅用于转换用户自己合法获取的本地音频文件。

FFmpeg 官方许可与源码获取：

- <https://ffmpeg.org/legal.html>
- <https://ffmpeg.org/download.html>

## 原始组件说明文本

```text
Libraries Used:
------------------------------------
FFmpeg:
FFmpeg is licensed under the GNU Lesser General Public License (LGPL) version 2.1 or later.
https://www.ffmpeg.org/legal.html

libopenh264
Above libraries are licensed under BSD license.

libmp3lame
Above libraries are licensed under LGPL.
```
