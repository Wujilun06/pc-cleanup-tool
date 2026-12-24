<div align="center">

<img src="./docs/logo.png" alt="PC Cleaner logo" width="96" />

# PC Cleaner

Review and clear Windows temporary files and app caches for WeChat, QQ, and DingTalk.

<p>
  <a href="https://github.com/Wujilun06/pc-cleanup-tool/releases/tag/v0.4.1"><img src="https://img.shields.io/badge/release-v0.4.1-e87924" alt="Release v0.4.1" /></a>
  <a href="#install"><img src="https://img.shields.io/badge/Windows-x64-0078D4" alt="Windows x64" /></a>
  <a href="#build-from-source"><img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10" /></a>
  <a href="./LICENSE"><img src="https://img.shields.io/badge/license-MIT-2ea44f" alt="MIT License" /></a>
</p>

<p><strong>English</strong> · <a href="./README.zh-Hans.md">简体中文</a></p>

<p>
  <a href="https://github.com/Wujilun06/pc-cleanup-tool/releases/download/v0.4.1/PC-Cleaner-v0.4.1-win-x64.exe"><strong>Download for Windows</strong></a> ·
  <a href="#usage">Getting started</a> ·
  <a href="#cleanup-tasks">Cleanup tasks</a> ·
  <a href="#build-from-source">Build from source</a> ·
  <a href="#contributing">Report an issue</a>
</p>

<img src="./docs/preview.png" alt="PC Cleaner in light mode showing six cleanup tasks, WeChat cache details and the activity log" width="100%" />

<sub>Interface preview with sample data · <a href="./docs/preview-dark.png">View dark mode</a></sub>

</div>

## Table of Contents

- [Install](#install)
- [Usage](#usage)
- [Cleanup tasks](#cleanup-tasks)
- [Settings and privacy](#settings-and-privacy)
- [Build from source](#build-from-source)
- [Thanks](#thanks)
- [Contributing](#contributing)
- [License](#license)

## Install

On **Windows x64**, download the executable from the [v0.4.1 release page](https://github.com/Wujilun06/pc-cleanup-tool/releases/tag/v0.4.1) and double-click it. The app unpacks and caches its runtime components on first launch. You do not need to install Python or .NET.

To download with PowerShell, open it in the folder where you want to save the executable and run the following commands.

```powershell
$url = 'https://github.com/Wujilun06/pc-cleanup-tool/releases/download/v0.4.1/PC-Cleaner-v0.4.1-win-x64.exe'
Invoke-WebRequest -Uri $url -OutFile '.\PC-Cleaner-v0.4.1-win-x64.exe'
```

### Dependencies

Only the Dism++ space recovery task requires a separate copy of Dism++. All other tasks work without it.

## Usage

**The app interface is in Simplified Chinese.** The steps below include the labels you’ll see on screen. Start with one task. To clear the WeChat cache, quit WeChat first.

1. Hover over **清理微信缓存** (Clear WeChat cache). Check the target folders under **功能说明** (Task details). If the task is unavailable, the card explains why.
2. Click the card and review the paths and sizes in the confirmation dialog. If a path is wrong, cancel, open **设置** (Settings), select your `xwechat_files` or `WeChat Files` folder and click **保存** (Save).
3. Confirm the cleanup and check **运行日志** (Activity log). If the app skipped files that were in use, close the programs using them and try again.

> [!WARNING]
> PC Cleaner deletes files directly. Back up important data first. **一键清理全部** (Clean all) lists tasks only and may include Windows Disk Cleanup. If you need to roll back to a previous version of Windows, run tasks individually and check for **以前的 Windows 安装** (Previous Windows installations) before proceeding. Deleting `Windows.old` removes that rollback option.

### CLI

By default, PC Cleaner requests administrator privileges at startup. You can decline and continue with limited access to some system tasks. To skip the prompt, run this command from the download folder.

```powershell
.\PC-Cleaner-v0.4.1-win-x64.exe --no-elevate
```

Use `--self-test` to run a read-only check. Exit code 0 means the check passed.

## Cleanup tasks

| Task | What it does |
| --- | --- |
| Windows temporary files (清理系统缓存) | Clears the current user’s `%TEMP%` folder while keeping the folder itself. Skips files in use and protected runtime directories. |
| WeChat (清理微信缓存) | Finds cache and temporary folders in current and older WeChat layouts, including `FileStorage\Cache` and `FileStorage\Temp`. |
| QQ (清理 QQ 缓存) | Clears `nt_temp`, logs and weather background caches under `Tencent Files`. |
| DingTalk (清理钉钉缓存) | Clears plugin caches, update packages, app resources and logs. Keeps chat databases and cached avatars. |
| Windows Disk Cleanup (系统磁盘清理) | Shows selected and excluded categories before you confirm. Windows Update cleanup can take a while. |
| Dism++ (Dism++ 空间回收) | Opens Dism++ so you can select items, scan and clean manually. Closing the guide leaves Dism++ running and hides the guide for the rest of the session. |

**Clean all** skips unavailable tasks and Dism++. It reports results for each task and stops if an unhandled error occurs.

## Settings and privacy

**重新自动检测路径** (Detect paths again) only fills in the fields. Click **保存** (Save) to store the theme and paths under `HKCU\Software\PCCleaner` for the current user. The registry values are `theme`, `wechat_root`, `qq_root`, `dingtalk_root` and `dismpp_path`. Remove usernames, account IDs and local paths before sharing logs.

## Build from source

Use Windows x64, Python 3.11 with tkinter and a .NET SDK that supports .NET 10. Run these commands from the repository root. The first build needs internet access to download Python dependencies and NuGet runtime packages. Before distributing a build, compare the bundled versions with the [notices](./THIRD-PARTY-NOTICES.md) and verify Microsoft runtime redistribution rights.

For 0.4.2 builds, the script uses the reviewed x64 VC++ runtime from Visual Studio Community 2026 or downloads the matching release package directly from Microsoft. It verifies both package and DLL hashes for downloads. Review the [distribution requirements](https://learn.microsoft.com/en-us/visualstudio/releases/2026/redistribution) before sharing a binary.

```powershell
py -3.11 -m venv venv
.\venv\Scripts\python.exe -m pip install PyInstaller==6.22.3
.\venv\Scripts\python.exe -B build.py
& '.\dist\电脑清理工具.exe' --self-test
```

The [build script](./build_wpf.py) runs the engine tests, bundles the Python backend with PyInstaller and publishes a self-contained .NET 10 WPF app. The bundle test deletes test files in an isolated temporary directory and checks that the app launches again. Once verification passes, the script backs up and replaces the existing executable.

- The [WPF interface](./src/Wpf/) handles themes, task cards, confirmation dialogs and logs. The layout switches from three columns to two in narrow windows.
- The [engine](./src/engine.py) exchanges newline-delimited UTF-8 JSON over standard streams. Each confirmation token works once. The [cleanup core](./src/pc_cleaner.py) defines tasks, path rules and system commands.
- To build the legacy Tk interface, use `build.py --legacy-tk` with Nuitka. The output goes to `dist/legacy/`. The [archived maintenance guide in Chinese](https://github.com/Wujilun06/pc-cleanup-tool/blob/59b06162146c5dda8337cba33c42fef87dd36bbc/readme.md) covers legacy packaging, DPI and widget issues.

## Thanks

Thanks to Dism++ for space recovery, PyInstaller for packaging the WPF app’s Python backend and Nuitka for packaging the legacy Tk app.

## Contributing

Ask questions or report bugs in [GitHub Issues](https://github.com/Wujilun06/pc-cleanup-tool/issues). Include your Windows version, PC Cleaner version, steps to reproduce and redacted logs. The project has no published pull request policy. Please discuss proposed code changes in an issue first.

## License

**WPF 0.4.2 and later** displays the [third-party component terms](./THIRD-PARTY-TERMS.md) before requesting elevation or starting the cleanup engine. Choose **同意并继续** to accept or **不同意并退出** to exit. A digest of the accepted terms is stored locally for the current Windows user. Acceptance does not approve any cleanup. Distributors must check their own redistribution rights and pass on the applicable protections.

[Download the optional license bundle](https://github.com/Wujilun06/pc-cleanup-tool/releases/download/v0.4.1/PC-Cleaner-licenses.zip)

Third-party components retain their own licenses. See [Third-party notices](./THIRD-PARTY-NOTICES.md) and the [original texts](./licenses/). In WPF builds starting with 0.4.1, open **设置 → 关于与许可** (Settings → About and licenses) to read them offline or select **导出全部** to save a text file.

PC Cleaner is available under the [MIT License](./LICENSE). You may use, modify and distribute the software, including commercially. Keep the copyright and permission notices in all copies or substantial portions of the software.

Copyright (c) 2026 [Wujilun06](https://github.com/Wujilun06)
