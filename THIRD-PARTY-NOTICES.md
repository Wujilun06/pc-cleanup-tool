# Third-party notices · 第三方组件声明

PC Cleaner’s own code is covered by the [MIT License](./LICENSE). The following
notices accompany the Windows x64 WPF build. Third-party components retain
their own terms. The original texts in [licenses](./licenses/) govern.

本项目的 MIT 许可证适用于项目自身代码。以下清单针对 Windows x64 的 WPF 构建。
第三方组件各自适用原许可。可从「设置 → 关于与许可」离线查阅和导出全部文本。

## .NET and WPF

- Microsoft.NETCore.App.Runtime.win-x64 10.0.15 — .NET Foundation and Contributors.
  [MIT](./licenses/dotnet/LICENSE.txt) · [Third-party notices](./licenses/dotnet/THIRD-PARTY-NOTICES.txt).
- Microsoft.WindowsDesktop.App.Runtime.win-x64 10.0.15 — .NET Foundation and Contributors.
  [MIT](./licenses/wpf/LICENSE.txt) · [WPF notices](./licenses/wpf/THIRD-PARTY-NOTICES.txt).

The runtime licenses and .NET notices come from the corresponding NuGet runtime
packs. [WPF notices](https://github.com/dotnet/wpf/blob/v10.0.15/THIRD-PARTY-NOTICES.TXT)
come from the matching upstream tag. Upstream notices may cover optional components.

## Python and native libraries

- CPython 3.11.9 — Python Software Foundation and contributors.
  [Python license bundle](./licenses/python/LICENSE.txt) includes historical Python
  licenses and notices for bzip2 1.0.8 and libffi. The bundle also covers optional
  components such as Tcl/Tk that are excluded from this WPF backend.
- [libffi 3.4.4](./licenses/python/libffi.txt) — MIT.
- [libmpdec](./licenses/python/libmpdec.txt) — Stefan Krah, BSD 2-Clause.
  Text from the [CPython 3.11.9 source header](https://github.com/python/cpython/blob/v3.11.9/Modules/_decimal/libmpdec/mpdecimal.c).
- [zlib 1.3.1](./licenses/python/zlib.txt) — Jean-loup Gailly and Mark Adler.
- [XZ Utils 5.2.5](./licenses/python/liblzma.txt) — only the liblzma portion is used by _lzma.
- OpenSSL 3.0.13 (libcrypto-3.dll) — [Apache License 2.0](./licenses/openssl/LICENSE.txt).
  Copyright (c) 1998-2024 The OpenSSL Project.
  Copyright (c) 1995-1998 Eric A. Young, Tim J. Hudson.

Versions follow [CPython’s Windows build inputs](https://github.com/python/cpython/blob/v3.11.9/PCbuild/get_externals.bat).

## PyInstaller

PyInstaller 6.22.3 — [COPYING and bootloader exception](./licenses/pyinstaller/COPYING.txt).
The compiled bootloader and loader use the upstream exception. The embedded
pyi_rth_inspect runtime hook is Copyright (c) 2021-2023, PyInstaller Development
Team, under the Apache License 2.0 included in [COPYING](./licenses/pyinstaller/COPYING.txt).

## Microsoft components and external tools

Microsoft runtime binaries, including VCRUNTIME140.dll from the Python
installation and vcruntime140_cor3.dll from the desktop runtime, remain subject
to their applicable terms. Review [Microsoft redistribution requirements](https://learn.microsoft.com/en-us/cpp/windows/redistributing-visual-cpp-files)
before distribution. This notice does not grant redistribution rights.

Windows supplies the Universal CRT, Disk Cleanup and system fonts. Dism++ is
provided separately by the user. Pillow is used by screenshot tests. Nuitka
is used for the separate legacy Tk build, which needs its own release review.

Windows 提供通用运行库、磁盘清理工具和系统字体。Dism++ 由用户另行提供。
Pillow 用于截图测试。旧版 Tk 构建使用 Nuitka，发布时需按实际依赖另行核对。
