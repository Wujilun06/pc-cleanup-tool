"""Build, verify and atomically install the self-contained WPF executable."""
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import sys
import time
from uuid import uuid4

ROOT = Path(__file__).resolve().parent
BUILD = ROOT / "build" / "fluent"
DIST = ROOT / "dist"
NAME = "电脑清理工具.exe"


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def run(*args):
    subprocess.run(args, check=True, cwd=ROOT)


def main():
    BUILD.mkdir(parents=True, exist_ok=True)
    DIST.mkdir(exist_ok=True)
    os.environ.update(DOTNET_CLI_HOME=str(BUILD), DOTNET_NOLOGO="1",
                      DOTNET_CLI_TELEMETRY_OPTOUT="1", PYTHONUTF8="1")
    old = DIST / NAME
    previous = digest(old) if old.exists() else None
    run(sys.executable, "-B", "tests/test_engine.py")
    worker = BUILD / "python" / "engine"
    if worker.exists():
        worker.rename(worker.with_name("prev-" + uuid4().hex))
    run(sys.executable, "-m", "PyInstaller", "--onedir", "--console", "--noupx",
        "--exclude-module", "tkinter", "--contents-directory", ".",
        "--name", "engine", "--distpath", worker.parent, "--workpath", BUILD / "work",
        "--specpath", BUILD, "src/engine.py")
    stage = BUILD / ("publish-" + uuid4().hex)
    project = "src/Wpf/Cleaner.csproj"
    run("dotnet", "restore", project, "--source", "https://api.nuget.org/v3/index.json",
        "-p:NuGetAudit=false", "--disable-build-servers")
    run("dotnet", "publish", project, "--no-restore", "-c", "Release", "-o", stage,
        "--disable-build-servers")
    candidate = stage / NAME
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
