"""Build production and a private, noninteractive Windows review harness."""
from pathlib import Path
import os
import ctypes
import json
import shutil
import subprocess
import sys
import tempfile
import time
import unittest
import uuid

ROOT = Path(__file__).resolve().parents[1]
SHELL = ["powershell.exe", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File"]


@unittest.skipUnless(sys.platform == "win32", "Requires Windows WPF")
class RuntimeTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        # WPF's pack URIs are sensitive to '#' in redirected Windows temp paths.
        temp = tempfile.TemporaryDirectory(prefix="xiaoba-runtime-", dir=ROOT)
        def cleanup():
            for _ in range(20):
                try:
                    temp.cleanup()
                    return
                except PermissionError:
                    time.sleep(.25)
            temp.cleanup()
        cls.addClassCleanup(cleanup)
        root = Path(temp.name) / "pet[1]"
        src = root / "desktop"
        shutil.copytree(ROOT / "desktop", src)
        cls.home = root / "profile"
        cls.exe = root / "outputs/xiaoba/desktop/XiaobaDesktop.exe"
        cls.src = src
        result = subprocess.run(SHELL+[str(src/"build.ps1")], capture_output=True, timeout=40)
        if result.returncode or cls.exe.stat().st_size < 1000000:
            raise RuntimeError(f"Bracketed path build failed: {result.stdout} {result.stderr}")
        (src/"Profile.cs").write_text(
            'namespace XiaobaDesktop { internal static class Profile { '
            f'internal static readonly string Home = System.Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") ?? @"{cls.home}"; '
            fr'internal static readonly string Channel = @"Local\XiaobaTest-{uuid.uuid4().hex}"; '
            '}}', encoding="utf-8")
        for checks in (ROOT / "tests").glob("*Checks.cs"):
            shutil.copy2(checks, src)
        result = subprocess.run(SHELL+[str(src/"build.ps1"), "-TestHarness"], capture_output=True, timeout=40)
        if result.returncode:
            raise RuntimeError(f"Harness build failed: {result.stdout} {result.stderr}")

    def check_runtime(self, name):
        args = [str(self.exe), name]
        if os.getenv("XIAOBA_RENDER_DIR"):
            dest = Path(os.environ["XIAOBA_RENDER_DIR"]).resolve()
            dest.mkdir(exist_ok=True, parents=True)
            args.append(str(dest))
        env = dict(os.environ, XIAOBA_TEST_PROFILE=str(self.home/name))
        recording = name == "room-life" and env.get("XIAOBA_ROUTINE_FRAMES")
        run = subprocess.run(args, capture_output=True, timeout=300 if recording else 100, env=env)
        self.assertEqual(run.returncode, 0, (run.stdout,run.stderr))
        print(run.stdout.decode(errors="replace"))

    def test_desktop_autonomous_window(self):
        self.check_runtime("pet-window-life")

    def test_desktop_delivery_priority(self):
        self.check_runtime("pet-window-interrupt")

    def test_desktop_memory_and_resume(self):
        self.check_runtime("pet-window-privacy")

    def test_desktop_clocks(self):
        self.check_runtime("pet-window-clocks")

    def test_desktop_float_and_day_credit(self):
        self.check_runtime("pet-window-float")

    def test_desktop_preferences_and_monitors(self):
        self.check_runtime("pet-window-display")

    def test_reduced_motion_click_sequence(self):
        self.check_runtime("pet-window-clicks")

    def test_developer_connections(self):
        self.check_runtime("connections")

    def test_messages(self):
        self.check_runtime("mail")

    def test_lake_book(self):
        self.check_runtime("lakebook")

    def test_lake_rules(self):
        self.check_runtime("lake-rules")

    def test_lake_view(self):
        self.check_runtime("lake")

    def test_shoal_rules(self):
        self.check_runtime("shoal-rules")

    def test_playroom(self):
        self.check_runtime("playroom")

    def test_room_journal(self):
        self.check_runtime("room-journal")

    def test_room_postcard(self):
        self.check_runtime("room-postcard")

    def test_room_album(self):
        self.check_runtime("room-album")

    def test_room_wardrobe(self):
        self.check_runtime("room-wardrobe")

    def test_room_furniture(self):
        self.check_runtime("room-furniture")

    def test_pet_life(self):
        self.check_runtime("pet-life")

    def test_room_life(self):
        self.check_runtime("room-life")

    def test_room_style(self):
        self.check_runtime("room-style")

    def test_room_drag(self):
        self.check_runtime("room-drag")

    def test_desktop_day(self):
        self.check_runtime("desktop-day")

    def test_desktop_aside(self):
        self.check_runtime("desktop-aside")

    def test_desktop_intent(self):
        self.check_runtime("desktop-intent")

    def test_room_walk(self):
        self.check_runtime("room-walk")

    def test_room_sketch(self):
        self.check_runtime("room-sketch")

    def test_room_habits(self):
        self.check_runtime("room-habits")

    def test_room_nature(self):
        self.check_runtime("room-nature")

    def test_room_delight(self):
        self.check_runtime("room-delight")

    def test_room_bond(self):
        self.check_runtime("room-bond")

    def test_room_visits(self):
        self.check_runtime("room-visits")

    def test_room_design(self):
        self.check_runtime("room-design")

    def test_room_scene(self):
        self.check_runtime("room")

    def test_room_placement(self):
        self.check_runtime("room-placement")

    def test_room_focus(self):
        self.check_runtime("room-focus")

    def test_room_routine(self):
        self.check_runtime("room-routine")

    def test_room_star_score(self):
        self.check_runtime("room-star-score")

    def test_room_volley(self):
        self.check_runtime("room-volley")

    def test_assistant(self):
        self.check_runtime("assistant")

    def test_build_notice(self):
        self.check_runtime("build-notice")

    def test_today_brief(self):
        self.check_runtime("today-brief")

    def test_inbox_previews_search_and_batch(self):
        self.check_runtime("inbox")

    def test_message_center_history_batch_and_undo(self):
        self.check_runtime("triage")

    def test_inbox_revisit_and_widen_search(self):
        self.check_runtime("revisit")

    def test_inbox_revisit_compact_english(self):
        self.check_runtime("revisit-en")

    def test_codex_reply_compaction(self):
        self.check_runtime("replies")

    def test_codex_reply_backlog(self):
        self.check_runtime("backlog")

    def test_chat_notification_mirror(self):
        self.check_runtime("chat")

    def test_drag_and_display_changes(self):
        self.check_runtime("interaction")

    def test_notification_priority(self):
        self.check_runtime("priority")

    def test_local_message_queries(self):
        self.check_runtime("query")

    def test_local_companion_commands(self):
        self.check_runtime("commands")

    def test_aggregate_windows_signals(self):
        self.check_runtime("signals")

    def test_persistent_memory(self):
        self.check_runtime("memory")

    def test_context_decisions_and_delivery(self):
        self.check_runtime("context")

    def test_memory_panel_controls(self):
        self.check_runtime("mind")

    def test_quick_menu_notifications_and_placement(self):
        self.check_runtime("quick")

    def test_release_checks_and_package_integrity(self):
        self.check_runtime("feed")

    def test_update_policy_controls_and_notifications(self):
        self.check_runtime("updates")

    def test_panel_navigation_search_and_drafts(self):
        self.check_runtime("navigation")

    def test_single_panel_window_and_reader_position(self):
        self.check_runtime("window")

    def test_focus_clock(self):
        self.check_runtime("focus")

    def test_companion_delivery_and_recovery(self):
        self.check_runtime("companion")

    def test_companion_controls_and_layout(self):
        self.check_runtime("panel")

    def test_focus_real_senders(self):
        # Separate client processes read the persisted clock. Opt into a real one-minute wait for local soak tests.
        home = self.home / "session"
        env = dict(os.environ, XIAOBA_TEST_PROFILE=str(home))

        def invoke(*args, body=b""):
            subprocess.run([str(self.exe), *args], input=body, capture_output=True, check=True, timeout=10, env=env)

        invoke("start-session")
        start = time.monotonic()
        for n in range(7):
            invoke("--notify", "构建", f"生成包 {n}", "结束")
        invoke("--codex-stop", body=b'{"hook_event_name":"Stop","last_assistant_message":"PRIVATE"}')
        invoke("--notify", "构建", "检查日志", "失败", "failed")
        invoke("--notify-json", body=b'{"source":"CI","title":"Confirm","state":"waiting"}')
        self.assertEqual(len(list((home / "history").glob("*.json"))), 10)
        self.assertFalse(list((home / "inbox").glob("*.json")))
        self.assertFalse((home / "child.ready").exists())
        if env.get("XIAOBA_WALL_CLOCK") == "1":
            time.sleep(max(0, 60.3 - (time.monotonic() - start)))
        invoke("finish-session")
        reports = list((home / "inbox").glob("*.json"))
        self.assertEqual(len(reports), 1)
        report = json.loads(reports[0].read_text("utf-8"))
        self.assertIn("9 条未读 · 1 条失败 · 1 条待处理", report["text"])
        self.assertNotIn("PRIVATE", str(report))
        self.assertEqual(len(list((home / "read").glob("*.json"))), 1)

    def test_geometry_and_mood(self):
        self.check_runtime("motion")

    def test_long_messages(self):
        self.check_runtime("layout")

    def test_pipes(self):
        for args in [["--play", "nap"], ["--codex-stop"]]:
            stamp = self.home/"child.ready"
            release = self.home/"child.ready.release"
            done = self.home/"child.ready.done"
            kernel = ctypes.WinDLL("kernel32", use_last_error=True)
            kernel.OpenProcess.restype = ctypes.c_void_p
            child = None
            try:
                result = subprocess.run([str(self.exe)]+args, input=b'{"hook_event_name":"Stop"}',
                                        capture_output=True, timeout=5,
                                        env=dict(os.environ, XIAOBA_TEST_PROFILE=str(self.home)))
                self.assertEqual(result.returncode, 0)
                for _ in range(80):
                    if stamp.exists():
                        break
                    time.sleep(.03)
                self.assertTrue(stamp.exists() and not done.exists(), "sender pipes must close before the GUI")
                child = kernel.OpenProcess(0x100000, False, int(stamp.read_text()))
                self.assertTrue(child)
            finally:
                release.touch()
                if child:
                    try:
                        self.assertEqual(kernel.WaitForSingleObject(ctypes.c_void_p(child), 5000), 0)
                    finally:
                        kernel.CloseHandle(ctypes.c_void_p(child))
                for _ in range(100):
                    if done.exists():
                        break
                    time.sleep(.04)
                time.sleep(.15)
                for path in (stamp, release, done):
                    path.unlink(missing_ok=True)


if __name__ == "__main__":
    unittest.main()
