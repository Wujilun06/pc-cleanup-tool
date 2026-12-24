"""Build, verify and atomically install the self-contained WPF executable."""
import hashlib
from importlib.metadata import version
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import time
from urllib.request import urlopen
from uuid import uuid4
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parent
BUILD = ROOT / "build" / "fluent"
DIST = ROOT / "dist"
NAME = "电脑清理工具.exe"

# Visual Studio Stable catalog, Microsoft.VC.14.52.CRT.Redist.X64.base.
VC_PACKAGE_SHA = "40d09d7e3ee369b84c7fb47cb76e773c54f2614e24d72fbcbf38a3821f67f86b"
VC_DLL_SHA = "eb1ee979bf02324712346e5bdbfc59c785388bc50d18cc2688aae4b0734915a0"
VC_PATH = "VC/Redist/MSVC/14.52.37025/x64/Microsoft.VC145.CRT/vcruntime140.dll"
VC_URL = ("https://download.visualstudio.microsoft.com/download/pr/"
          f"aad09a18-fd5d-45d3-91e5-9fc87e932d9f/{VC_PACKAGE_SHA}/"
          "Microsoft.VC.14.52.CRT.Redist.X64.base.vsix")


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def microsoft_runtime():
    """Use a reviewed x64 release binary, never a DLL discovered on PATH."""
    installed = Path(os.environ["ProgramFiles"]) / "Microsoft Visual Studio/18/Community" / VC_PATH
    if installed.is_file() and digest(installed) == VC_DLL_SHA:
        return installed.read_bytes()
    package = BUILD / VC_URL.rsplit("/", 1)[1]
    if not package.exists():
        with urlopen(VC_URL, timeout=90) as response:
            data = response.read()
        if hashlib.sha256(data).hexdigest() != VC_PACKAGE_SHA:
            raise RuntimeError("VC Redist download failed integrity check")
        package.write_bytes(data)
    if digest(package) != VC_PACKAGE_SHA:
        raise RuntimeError(f"Invalid Visual Studio Redist package: {package}")
    with ZipFile(package) as archive:
        dll = archive.read("Contents/" + VC_PATH)
    if hashlib.sha256(dll).hexdigest() != VC_DLL_SHA:
        raise RuntimeError("VC Redist x64 DLL failed integrity check")
    return dll


def run(*args):
    subprocess.run(args, check=True, cwd=ROOT)


def main():
    BUILD.mkdir(parents=True, exist_ok=True)
    # Only use the selected Python installation and Windows for DLL discovery.
    dotnet = shutil.which("dotnet")
    if not dotnet:
        raise RuntimeError("Install a .NET SDK supporting .NET 10.")
    system = Path(os.environ["SystemRoot"])
    python = Path(sys.base_prefix)
    os.environ["PATH"] = os.pathsep.join(map(str, [
        Path(sys.executable).parent, python, python / "DLLs",
        system / "System32", system, Path(dotnet).parent]))
    for name in ("PYTHONHOME", "PYTHONPATH"):
        os.environ.pop(name, None)
    DIST.mkdir(exist_ok=True)
    os.environ.update(DOTNET_CLI_HOME=str(BUILD), DOTNET_NOLOGO="1",
                      PYINSTALLER_CONFIG_DIR=str(BUILD / "pyi-cache"),
                      DOTNET_CLI_TELEMETRY_OPTOUT="1", PYTHONUTF8="1")
    old = DIST / NAME
    previous = digest(old) if old.exists() else None
    run(sys.executable, "-B", "tests/test_engine.py")
    worker = BUILD / "python" / "engine"
    if worker.exists():
        worker.rename(worker.with_name("prev-" + uuid4().hex))
    run(sys.executable, "-I", "-m", "PyInstaller", "--clean", "--onedir", "--console", "--noupx",
        "--exclude-module", "tkinter", "--contents-directory", ".",
        "--name", "engine", "--distpath", worker.parent, "--workpath", BUILD / "work",
        "--specpath", BUILD, "src/engine.py")
    for dll in worker.rglob("*.dll"):
        if dll.name.lower().startswith(("ucrtbase.", "api-ms-win-")):
            raise RuntimeError(f"Unexpected system DLL in Python bundle: {dll.name}")
        if not any(p.is_file() and digest(p) == digest(dll)
                   for p in (python / dll.name, python / "DLLs" / dll.name)):
            raise RuntimeError(f"Unexpected Python DLL source: {dll.name}")
    (worker / "VCRUNTIME140.dll").write_bytes(microsoft_runtime())
    stage = BUILD / ("publish-" + uuid4().hex)
    project = "src/Wpf/Cleaner.csproj"
    run(dotnet, "restore", project, "--source", "https://api.nuget.org/v3/index.json",
        "-p:NuGetAudit=false", "--disable-build-servers")
    run(dotnet, "publish", project, "--no-restore", "-c", "Release", "-o", stage,
        "--disable-build-servers")
    candidate = stage / NAME
    deps = ROOT / "src/Wpf/bin/Release/net10.0-windows/win-x64" / NAME.replace(".exe", ".deps.json")
    packages = [k.removeprefix("runtimepack.") for k in
                json.loads(deps.read_text(encoding="utf-8-sig"))["libraries"]]
    notices = (ROOT / "THIRD-PARTY-NOTICES.md").read_text(encoding="utf-8")
    components = [f"CPython {sys.version.split()[0]}", f"PyInstaller {version('pyinstaller')}"]
    for prefix in ("Microsoft.NETCore.App.Runtime.win-x64", "Microsoft.WindowsDesktop.App.Runtime.win-x64"):
        components.append(next((k.replace("/", " ") for k in packages if k.startswith(prefix + "/")),
                               f"{prefix} (unknown)"))
    for component in components:
        if component not in notices:
            print(f"请核对并更新第三方许可证及版本：{component}", file=sys.stderr)
    if list(stage.iterdir()) != [candidate]:
        raise RuntimeError("发布目录不是单文件，停止替换")
    run(sys.executable, "-B", "tests/check_bundle.py", candidate)
    if (digest(old) if old.exists() else None) != previous:
        raise RuntimeError("构建时目标文件发生变化，停止替换")
    if previous:
        backup = DIST / "电脑清理工具.原版-0.3.0.exe"
        if not backup.is_file() or digest(backup) != previous:
            backup = DIST / f"电脑清理工具.备份-{time.time_ns()}.exe"
            shutil.copy2(old, backup)
        if digest(backup) != previous:
            raise RuntimeError("备份校验失败")
        print("已校验备份", backup)
    expected = digest(candidate)
    os.replace(candidate, old)
    if digest(old) != expected:
        raise RuntimeError("发布文件校验失败")
    print("已发布", old, old.stat().st_size, "bytes, SHA256", expected)


if __name__ == "__main__":
    main()
