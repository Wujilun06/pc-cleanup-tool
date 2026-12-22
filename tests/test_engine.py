"""Isolated business and WPF protocol regression tests. No writes to the real registry."""
import os
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import Mock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src"))
import engine
import pc_cleaner as pc


class EngineTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.base = Path(self.tmp.name)
        self.p = self.base / "临时目录"
        self.p.mkdir()
        self.settings = {}
        self.service = engine.Engine()
        self.patch(pc, "reg_get", self.settings.get)
        self.patch(pc, "reg_set", self.settings.__setitem__)
        self.patch(pc, "temp_dir", lambda: str(self.p))
        self.patch(pc, "detect_root", lambda key: str(self.base / key))
        self.patch(pc, "_dingtalk_roots", lambda: [str(self.base / "dingtalk")])
        self.patch(pc, "find_dismpp_path", lambda: "")
        self.patch(pc, "cleanmgr_exe", lambda: str(self.base / "cleanmgr.exe"))
        self.patch(pc, "RUNTIME_DIRS", set())
        pc.LOG.clear()

    def patch(self, owner, name, replacement):
        ctx = patch.object(owner, name, replacement)
        self.addCleanup(ctx.stop)
        return ctx.start()

    def send(self, op, **kwargs):
        return self.service.handle(dict(op=op, **kwargs))

    def run_task(self, key):
        proposal = self.send("prepare", key=key)
        return self.send("execute", token=proposal["token"])

    def fixture(self, path):
        path = self.base / path
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text("演示", encoding="utf8")
        return path

    def test_registration(self):
        self.assertEqual([t["key"] for t in self.send("init")["tasks"]],
                         ["temp", "wechat", "qq", "dingtalk", "cleanmgr", "dismpp"])
        self.assertEqual([t["enabled"] for t in self.send("refresh")["tasks"]],
                         [True, False, False, False, False, False])
        with self.assertRaises(RuntimeError):
            self.send("prepare", key="qq")

    def test_cancellation_and_replay(self):
        marker = self.fixture(self.p / "cancel.tmp")
        token = self.send("prepare", key="temp")["token"]
        self.send("cancel", token=token)
        with self.assertRaises(ValueError):
            self.send("execute", token=token)
        self.assertTrue(marker.exists())
        token = self.send("prepare", key="temp")["token"]
        with self.assertRaises(ValueError):
            self.send("execute", token="wrong")
        self.assertTrue(marker.exists())

    def test_runtime_protection(self):
        runtime = self.p / ".net" / "电脑清理工具" / "hash"
        pc.RUNTIME_DIRS.add(str(runtime))
        keep = self.fixture(runtime / "engine" / "engine.exe")
        junk = self.fixture(self.p / "other" / "tmp.txt")
        for _ in range(2):
            self.run_task("temp")
            self.assertTrue(keep.exists())
            self.assertTrue(self.p.exists())
            self.assertFalse(junk.exists())
        self.assertIn("任务完成", pc.LOG.text())
        self.send("clear")
        self.assertEqual(pc.LOG.text(), "")

    def test_cache_targets(self):
        delete = [self.fixture(name) for name in ("wechat/账号/cache/临时.bin",
                  "wechat/a/FileStorage/Temp/x", "qq/id/nt_data/Log/file",
                  "dingtalk/adacb123_v3/EAppFiles/x", "dingtalk/plugins/plugin")]
        keep = [self.fixture(name) for name in ("wechat/a/FileStorage/File/doc", "qq/id/nt_data/Msg/db",
                "dingtalk/adacb123_v3/DBFiles/db", "dingtalk/adacb123_v3/AvatarFiles/photo")]
        for app in pc.APP_LABEL:
            self.run_task(app)
        self.assertTrue(all(f.parent.is_dir() and not f.exists() for f in delete))
        self.assertTrue(all(f.exists() for f in keep))

    def test_batch_order_and_failure(self):
        calls = []
        for task in self.service.tasks.values():
            task.available = lambda t=task: (t.key != "qq", "")
            task.run = lambda t=task: calls.append(t.key)
        self.run_task("all")
        self.assertEqual(calls, ["temp", "wechat", "dingtalk", "cleanmgr"])
        self.service.tasks["wechat"].run = Mock(side_effect=RuntimeError("mock"))
        calls.clear()
        with self.assertRaises(RuntimeError):
            self.run_task("all")
        self.assertEqual(calls, ["temp"])

    def test_save_only_explicitly(self):
        draft = self.send("paths")
        self.assertFalse(self.settings)
        draft["wechat"] = "  示例  "
        self.send("save", paths=draft, theme="light")
        self.assertEqual(self.settings["wechat_root"], "示例")
        self.assertEqual(self.settings["theme"], "light")
        self.assertEqual(set(self.settings), {"wechat_root", "qq_root", "dingtalk_root", "dismpp_path", "theme"})

    def test_cleanmgr_mock(self):
        exe = self.fixture("cleanmgr.exe")
        self.patch(pc, "list_volumecache", lambda: [(k, v, False) for k,v in pc.VOLCACHE_EXCLUDE.items()])
        write = self.patch(pc, "write_cleanmgr_stateflags", Mock(return_value=4))
        proc = self.patch(pc.subprocess, "Popen", Mock())
        proc.return_value.wait.return_value = 0
        self.run_task("cleanmgr")
        write.assert_called_once()
        self.assertEqual(proc.call_args.args[0], [str(exe), "/sagerun:1", "/D", "C"])

    def test_guide(self):
        exe = self.fixture("Dism++x64.exe")
        self.patch(pc, "find_dismpp_path", lambda: str(exe))
        proc = self.patch(pc.subprocess, "Popen", Mock()).return_value
        window = self.patch(engine, "dism_window", Mock(return_value=33))
        self.assertEqual(len(self.run_task("dismpp")["steps"]), 4)
        proc.poll.return_value = None
        self.assertFalse(self.send("poll")["closed"])
        proc.poll.return_value = 0
        window.return_value = 0
        self.assertTrue(self.send("poll")["closed"])
        window.return_value = 44
        self.assertEqual(self.run_task("dismpp")["hwnd"], 44)
        self.send("dismiss")
        self.assertFalse(self.run_task("dismpp"))
        proc.terminate.assert_not_called()


if __name__ == "__main__":
    unittest.main(verbosity=2)
