"""WPF 的本地后台进程。标准流逐行传送 UTF-8 JSON，单线程串行处理请求。"""
import ctypes
import ctypes.wintypes as wt
import json
import os
from pathlib import Path
import secrets
import subprocess
import sys
import time
import traceback

import pc_cleaner as pc


def dism_window():
    """只匹配 Dism++ 主窗，避免把自己的引导窗计为外部窗口。"""
    user = ctypes.WinDLL("user32")
    result = []
    callback = ctypes.WINFUNCTYPE(wt.BOOL, wt.HWND, wt.LPARAM)

    @callback
    def inspect(hwnd, _):
        pid = wt.DWORD()
        user.GetWindowThreadProcessId(wt.HWND(hwnd), ctypes.byref(pid))
        if pid.value == os.getppid() or not user.IsWindowVisible(wt.HWND(hwnd)):
            return True
        title = ctypes.create_unicode_buffer(512)
        user.GetWindowTextW(wt.HWND(hwnd), title, len(title))
        if "dism++" in title.value.lower():
            result.append(hwnd)
            return False
        return True

    user.EnumWindows(inspect, 0)
    return result[0] if result else 0


def paths():
    roots = {key: pc.detect_root(key) for key in pc.APP_LABEL}
    roots["dismpp"] = pc.find_dismpp_path()
    return roots


class Engine:
    def __init__(self):
        self.tasks = {cls.key: cls() for cls in pc.TASK_REGISTRY}
        self.pending = None
        self.dism = None
        self.dismissed = False

    def state(self, loading=False):
        items = []
        for t in sorted(self.tasks.values(), key=lambda task: task.order):
            enabled, reason = (False, "正在检测…") if loading else t.available()
            items.append(dict(key=t.key, name=t.name, desc=t.desc, icon=t.icon,
                              enabled=enabled, reason=reason))
        return dict(tasks=items, theme=pc.reg_get("theme") or "dark",
                    version=pc.APP_VER, admin=pc.is_admin(), help=pc.DEFAULT_HELP)

    def prepare(self, key):
        self.pending = None
        if key == "all":
            todo = [t for t in self.tasks.values()
                    if not getattr(t, "interactive", False) and t.available()[0]]
            if not todo:
                raise RuntimeError("当前没有可用的清理任务。")
            title = "确认一键清理全部？"
            names = "\n".join(f"  • {t.name}" for t in todo)
            body = (f"将依次执行以下 {len(todo)} 个任务：\n\n{names}\n\n"
                    "每项会单独统计结果。发生未处理的错误时停止后续任务。\n"
                    "Dism++ 需要手动操作，不包含在本次清理中。")
            name = "一键清理全部"
        else:
            task = self.tasks[key]
            ok, reason = task.available()
            if not ok:
                raise RuntimeError(reason)
            title, body = task.describe()
            todo, name = [task], task.name
        token = secrets.token_hex(16)
        self.pending = (token, name, todo)
        return dict(title=title, body=body, token=token)

    def start_dism(self, task):
        path = pc.find_dismpp_path()
        if not path or not os.path.isfile(path):
            raise FileNotFoundError("请在设置中指定 Dism++ 程序路径。")
        pc.LOG.info(f"启动 Dism++: {path}")
        proc = subprocess.Popen([path], creationflags=subprocess.CREATE_NEW_PROCESS_GROUP,
                                stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                                stderr=subprocess.DEVNULL)
        deadline = time.monotonic() + 10
        while time.monotonic() < deadline:
            hwnd = dism_window()
            if hwnd:
                pc.LOG.ok("Dism++ 已启动")
                if self.dismissed:
                    pc.LOG.info("本次会话已关闭引导，Dism++ 保持打开")
                    return {}
                self.dism = proc
                return dict(hwnd=hwnd, steps=pc.DismPPGuide.STEPS)
            if proc.poll() is not None:
                break
            time.sleep(.25)
        if proc.poll() is None:
            proc.terminate()
        raise RuntimeError(f"{task.name} 启动后 10 秒内未检测到主窗口，请检查路径和运行依赖。")

    def handle(self, req):
        op = req["op"]
        if op == "init":
            pc.LOG.info(f"{pc.APP_NAME} v{pc.APP_VER} 启动")
            pc.LOG.info("管理员权限: " + ("是" if pc.is_admin() else "否"))
            pc.LOG.info(f"系统临时目录: {pc.temp_dir()}")
            return self.state(loading=True)
        if op == "refresh":
            return self.state()
        if op == "clear":
            pc.LOG.clear()
            return {}
        if op == "poll":
            closed = self.dism is None or (self.dism.poll() is not None and not dism_window())
            if closed:
                self.dism = None
                pc.LOG.ok("Dism++ 已关闭，引导窗自动关闭")
            return dict(closed=closed)
        if op == "dismiss":
            self.dismissed, self.dism = True, None
            pc.LOG.info("已关闭引导窗，Dism++ 保持打开，本次会话不再提示")
            return {}
        if self.dism is not None:
            raise RuntimeError("请先完成 Dism++ 操作")
        if op in ("execute", "cancel"):
            pending, self.pending = self.pending, None
            if not pending or pending[0] != req["token"]:
                raise ValueError("请重新确认任务")
            _, name, todo = pending
            if op == "cancel":
                pc.LOG.info(f"用户取消：{name}")
                return {}
            pc.LOG.info("=" * 52)
            pc.LOG.info(f"任务开始：{name}")
            for task in todo:
                if task.key == "dismpp":
                    return self.start_dism(task)
                task.run()
            pc.LOG.ok(f"任务完成：{name}")
            return {}
        self.pending = None
        if op == "prepare":
            return self.prepare(req["key"])
        if op == "paths":
            return paths()
        if op == "save":
            values = req["paths"]
            if req["theme"] not in pc.THEMES:
                raise ValueError("未知主题")
            for key in (*pc.APP_LABEL, "dismpp"):
                field = "dismpp_path" if key == "dismpp" else key + "_root"
                pc.reg_set(field, values[key].strip())
            pc.reg_set("theme", req["theme"])
            pc.LOG.info("设置已保存，已重新检测各软件数据目录")
            return self.state()
        raise ValueError("未知请求")


def serve():
    if getattr(sys, "frozen", False):
        bundle = Path(sys.executable).resolve().parent.parent
        # .NET 10 的单文件运行时可将 coreclr 静态链接到宿主。
        if (bundle / "电脑清理工具.dll").is_file():
            pc.RUNTIME_DIRS.add(str(bundle))
        pc.RUNTIME_DIRS.add(str(Path(sys.executable).parent))
    sys.stdin.reconfigure(encoding="utf-8")
    sys.stdout.reconfigure(encoding="utf-8", newline="\n")

    def send(**payload):
        print(json.dumps(payload, ensure_ascii=False), flush=True)

    pc.LOG.add_sink(lambda line, level: send(log=line, level=level))
    engine = Engine()
    for line in sys.stdin:
        try:
            data = engine.handle(json.loads(line))
        except Exception:
            engine.pending = None
            pc.LOG.error("操作失败")
            send(error=traceback.format_exc())
        else:
            send(data=data)


if __name__ == "__main__":
    serve()
