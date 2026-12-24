<div align="center">

<img src="./docs/logo.png" alt="电脑清理工具图标" width="96" />

# 电脑清理工具

清理 Windows 临时文件和微信、QQ、钉钉缓存。先查看清理范围，再决定是否执行。

<p>
  <a href="https://github.com/Wujilun06/pc-cleanup-tool/releases/tag/v0.4.1"><img src="https://img.shields.io/badge/release-v0.4.1-e87924" alt="发布版本 v0.4.1" /></a>
  <a href="#安装"><img src="https://img.shields.io/badge/Windows-x64-0078D4" alt="Windows x64" /></a>
  <a href="#从源码构建"><img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10" /></a>
  <a href="./LICENSE"><img src="https://img.shields.io/badge/license-MIT-2ea44f" alt="许可证 MIT" /></a>
</p>

<p><a href="./README.md">English</a> · <strong>简体中文</strong></p>

<p>
  <a href="https://github.com/Wujilun06/pc-cleanup-tool/releases/download/v0.4.1/PC-Cleaner-v0.4.1-win-x64.exe"><strong>下载 Windows 版</strong></a> ·
  <a href="#使用">快速上手</a> ·
  <a href="#清理范围">清理范围</a> ·
  <a href="#从源码构建">从源码构建</a> ·
  <a href="#贡献指南">反馈问题</a>
</p>

<img src="./docs/preview.png" alt="电脑清理工具浅色界面，展示六项任务、微信缓存清理说明和运行日志" width="100%" />

<sub>界面预览（示例数据） · <a href="./docs/preview-dark.png">查看深色主题</a></sub>

</div>

## 目录

- [安装](#安装)
- [使用](#使用)
- [清理范围](#清理范围)
- [设置与隐私](#设置与隐私)
- [从源码构建](#从源码构建)
- [致谢](#致谢)
- [贡献指南](#贡献指南)
- [许可证](#许可证)

## 安装

在 **Windows x64** 上，从 [v0.4.1 发布页](https://github.com/Wujilun06/pc-cleanup-tool/releases/tag/v0.4.1) 下载单文件程序，双击即可启动。无需安装 Python 或 .NET。首次启动会解包并缓存运行组件。

也可以在目标文件夹打开 PowerShell，下载到当前目录。

```powershell
$url = 'https://github.com/Wujilun06/pc-cleanup-tool/releases/download/v0.4.1/PC-Cleaner-v0.4.1-win-x64.exe'
Invoke-WebRequest -Uri $url -OutFile '.\PC-Cleaner-v0.4.1-win-x64.exe'
```

### 依赖

仅「Dism++ 空间回收」需要自行准备 Dism++。其他任务可以独立使用。

## 使用

**第一次使用建议只选一项。** 例如，想清理微信缓存时，先退出微信，再按以下步骤操作。

1. 将鼠标移到「清理微信缓存」上，在「功能说明」中查看目标目录。若卡片不可用，查看卡片下方的原因。
2. 点击卡片，在确认窗口核对路径和待清理内容。路径不对时取消，打开「设置」，选择 `xwechat_files` 或 `WeChat Files` 目录，点击「保存」。
3. 确认后查看「运行日志」。被占用的文件可能会跳过，关闭相关程序后再试。

> [!WARNING]
> 清理会直接删除文件，请先备份重要数据。「一键清理全部」只列出将执行的任务，可能包含系统磁盘清理。若需要保留旧版 Windows 以便回退，请单独检查「系统磁盘清理」中的「以前的 Windows 安装」，避免删除 `Windows.old`。

### 命令行（CLI）

在下载目录运行以下命令，可跳过启动时的管理员权限请求。普通权限下，部分系统清理功能可能受限。

```powershell
.\PC-Cleaner-v0.4.1-win-x64.exe --no-elevate
```

默认启动会请求管理员权限。取消授权后仍可继续。使用 `--self-test` 可执行只读自检，成功时退出码为 0。

## 清理范围

| 任务 | 清理内容与限制 |
| --- | --- |
| 清理系统缓存 | 清理当前用户的 `%TEMP%`，保留临时目录本身，跳过被占用的文件和受保护的运行目录。 |
| 清理微信缓存 | 匹配新旧版微信数据目录中的缓存和临时目录，如 `FileStorage\Cache`、`FileStorage\Temp`。 |
| 清理 QQ 缓存 | 清理 `Tencent Files` 下的 `nt_temp`、日志和天气背景缓存等。 |
| 清理钉钉缓存 | 处理插件缓存、升级包、应用资源和日志，保留聊天数据库与头像缓存。 |
| 系统磁盘清理 | 调用 Windows 磁盘清理。确认前可查看选中项和排除项，Windows 更新清理可能耗时较长。 |
| Dism++ 空间回收 | 启动外部程序，由你手动选择、扫描和清理。关闭引导窗不会退出 Dism++，本次会话不再显示引导。 |

批量清理跳过不可用的任务和需要手动操作的 Dism++。每项单独统计，遇到未处理的异常时停止后续任务。

## 设置与隐私

「重新自动检测路径」只回填结果。点击「保存」后，主题和路径才会写入当前用户的 `HKCU\Software\PCCleaner`，对应 `theme`、`wechat_root`、`qq_root`、`dingtalk_root` 和 `dismpp_path`。分享日志前请遮盖用户名、账号和本机路径。

## 从源码构建

在 Windows x64 上准备含 tkinter 的 Python 3.11 和支持 .NET 10 的 SDK。以下命令在仓库根目录运行，首次构建需联网获取 Python 依赖和 NuGet 运行时包。分发前请对照[第三方组件声明](./THIRD-PARTY-NOTICES.md)核对实际版本，并确认微软运行库再分发授权。

构建 0.4.2 时，脚本优先使用 Visual Studio Community 2026 中已核对的 x64 VC++ 运行库。若未找到匹配版本，将直接从微软下载对应正式包，校验包和 DLL 的摘要。公开分发前请核对[微软再分发清单](https://learn.microsoft.com/en-us/visualstudio/releases/2026/redistribution)。

```powershell
py -3.11 -m venv venv
.\venv\Scripts\python.exe -m pip install PyInstaller==6.22.3
.\venv\Scripts\python.exe -B build.py
& '.\dist\电脑清理工具.exe' --self-test
```

[构建脚本](./build_wpf.py) 运行引擎测试，用 PyInstaller 打包 Python 后台，再发布 .NET 10 自包含的 WPF 程序。打包验证会在隔离的临时目录中实际清理测试文件，并检查再次启动。验证通过后，脚本备份并替换已有成品。

- [WPF 界面](./src/Wpf/) 负责主题、任务卡片、确认窗口和日志。窄窗口会从三列切换为两列。
- [后台引擎](./src/engine.py) 通过标准流交换逐行 UTF-8 JSON。确认令牌只能使用一次。[清理核心](./src/pc_cleaner.py) 定义任务、路径规则和系统命令。
- 维护旧版 Tk 界面时，使用 `build.py --legacy-tk` 和 Nuitka，产物在 `dist/legacy/`。[历史维护手册](https://github.com/Wujilun06/pc-cleanup-tool/blob/59b06162146c5dda8337cba33c42fef87dd36bbc/readme.md) 保留了旧版打包、DPI 和控件排障记录。

## 致谢

感谢 Dism++ 提供空间回收工具，感谢 PyInstaller 和 Nuitka 分别为 WPF 后台和旧版 Tk 程序提供打包支持。

## 贡献指南

欢迎在 [GitHub Issues](https://github.com/Wujilun06/pc-cleanup-tool/issues) 提问或报告问题。请附上 Windows 版本、工具版本、复现步骤和脱敏日志。仓库尚未说明是否接受 PR，如有代码改动建议，请先在 Issue 中讨论。

## 许可证

**WPF 0.4.2 起**，程序会在请求管理员权限和启动清理引擎前显示[第三方组件使用条款](./THIRD-PARTY-TERMS.md)。可选择「同意并继续」或「不同意并退出」。同意记录仅在当前用户本机保存条款摘要，不代表同意清理文件。分发者须核实自身授权并向下游传递适用条款。

[下载许可原文压缩包（可选）](https://github.com/Wujilun06/pc-cleanup-tool/releases/download/v0.4.1/PC-Cleaner-licenses.zip)

第三方组件各自适用原许可证，详见[第三方组件声明](./THIRD-PARTY-NOTICES.md)和[许可原文](./licenses/)。从 WPF 版 0.4.1 起，打开「设置 → 关于与许可」即可离线查阅，点击「导出全部」可保存为文本文件。

本项目采用 [MIT 许可证](./LICENSE)。你可以使用、修改、分发和商用本项目。复制或分发本软件的全部或实质性部分时，请保留版权声明和许可声明。

Copyright (c) 2026 [Wujilun06](https://github.com/Wujilun06)
