"""Cold/warm launch and real temp cleanup in a disposable sandbox only."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time


def check_bundle(source: Path):
    work = Path(__file__).resolve().parents[1] / "build" / "fluent"
    work.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="pccleaner-check-", dir=work) as scratch:
        root = Path(scratch).resolve()
        portable = root / "独立 目录"
        portable.mkdir()
        exe = portable / source.name
        shutil.copyfile(source, exe)
        target = root / "模拟 Temp"
        target.mkdir()
        unpack = target / ".net"
        env = dict(os.environ, TEMP=str(target), TMP=str(target),
                   PATH=str(Path(os.environ["SystemRoot"]) / "System32"),
                   DOTNET_BUNDLE_EXTRACT_BASE_DIR=str(unpack))
        for key in ("PYTHONHOME", "PYTHONPATH", "VIRTUAL_ENV", "DOTNET_ROOT"):
            env.pop(key, None)

        def check_launch():
            start = time.monotonic()
            subprocess.run([exe, "--self-test"], env=env, cwd=portable, timeout=150, check=True)
            if list(portable.iterdir()) != [exe]:
                raise RuntimeError("Unexpected sidecar file")
            print(f"Single EXE self-test passed ({time.monotonic()-start:.2f}s)")

        check_launch()
        [worker] = unpack.glob("*/*/engine/engine.exe")
        before = {f.relative_to(unpack): f.stat().st_size for f in unpack.rglob("*") if f.is_file()}
        if not any(f.name == "电脑清理工具.dll" for f in before):
            raise RuntimeError("Host files not found")
        marker = target / "dummy.tmp"
        marker.write_text("disposable")
        with subprocess.Popen([worker], env=env, cwd=worker.parent, stdin=subprocess.PIPE,
                              stdout=subprocess.PIPE, text=True, encoding="utf8") as proc:
            def call(**payload):
                proc.stdin.write(json.dumps(payload) + "\n")
                proc.stdin.flush()
                for line in proc.stdout:
                    msg = json.loads(line)
                    if "error" in msg:
                        raise RuntimeError(msg["error"])
                    if "data" in msg:
                        return msg["data"]
                raise RuntimeError("Unexpected EOF")

            proposal = call(op="prepare", key="temp")
            if (proposal["body"].splitlines()[1].strip() != str(target)
                    or target.resolve().parent != root or target.is_symlink()):
                raise RuntimeError("Unexpected target, refused to execute")
            call(op="execute", token=proposal["token"])
            proc.stdin.close()
            proc.wait(timeout=20)
        if marker.exists() or not target.exists():
            raise RuntimeError("Test temp file was not cleared correctly")
        after = {f.relative_to(unpack): f.stat().st_size for f in unpack.rglob("*") if f.is_file()}
        if not before or before != after:
            raise RuntimeError("Active runtime was modified")
        print(f"Temp cleanup passed, all {len(before)} runtime files preserved")
        check_launch()


if __name__ == "__main__":
    check_bundle(Path(sys.argv[1]).resolve())
