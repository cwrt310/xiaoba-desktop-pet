"""Run the real Windows handoff in an isolated folder with tiny test executables."""
from pathlib import Path
import hashlib
import os
import shutil
import subprocess
import sys
import tempfile
import time
import unittest

ROOT = Path(__file__).resolve().parents[1]

# The probe never starts the real pet or accesses a user profile.
PROBE = r'''
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using XiaobaDesktop;
[assembly: AssemblyVersion("VERSION")]
[assembly: AssemblyFileVersion("VERSION")]
[assembly: AssemblyProduct("Xiaoba Desktop Pet")]
INFORMATIONAL
namespace XiaobaDesktop { static class Profile { internal const string Channel = @"Local\XiaobaProbe-CHANNEL"; } }
class Probe {
    static int Main(string[] args) {
        if (args[0] == "--apply-update") return UpdateSwap.Apply();
        if (UpdateSwap.IsRestart(args)) {
            if (args[0] == "--updated" && File.Exists("fail-start")) return 1;
            UpdateSwap.Restart = args;
            UpdateSwap.OnLoaded();
            File.WriteAllText("started",args[0] + " " + Assembly.GetExecutingAssembly().GetName().Version);
            for (int i=0;i<100 && Directory.GetFiles(".", "*.apply.exe").Length>0;i++) Thread.Sleep(50);
            return 0;
        }
        using (var swap = new UpdateSwap()) {
            File.Copy("candidate", swap.Stage);
            try { swap.Prepare(args[1]); }
            catch (IOException) { return 3; }
            if (args[0] == "cancel") return 0;
            if (args[0] == "changed") File.AppendAllText(swap.Stage,"changed");
            swap.Commit();
        }
        return 0;
    }
}
'''


@unittest.skipUnless(sys.platform == "win32", "Requires .NET Framework and Windows file sharing")
class SwapTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        temp = tempfile.TemporaryDirectory(prefix="xiaoba-handoff-", dir=ROOT)
        def cleanup():
            # OnLoaded is signalled just before Windows releases the test image.
            for attempt in range(30):
                try:
                    temp.cleanup()
                    return
                except PermissionError:
                    if attempt == 29:
                        raise
                    time.sleep(.1)
        cls.addClassCleanup(cleanup)
        cls.base = Path(temp.name)
        fx = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319"
        for version in ["1.0.0", "1.1.0", "2.0.0-preview.1", "2.0.0", "2.0.0-preview.01"]:
            folder = cls.base / version
            folder.mkdir()
            src = folder / "Probe.cs"
            number = version.partition("-")[0] + ".0"
            info = f'[assembly: AssemblyInformationalVersion("{version}")]' if "-" in version else ""
            src.write_text(PROBE.replace("VERSION", number).replace("CHANNEL", cls.base.name)
                           .replace("INFORMATIONAL", info), encoding="utf-8")
            cmd = [str(fx / "csc.exe"), "/nologo", "/codepage:65001", "/target:winexe",
                   "/out:" + str(folder / "XiaobaDesktop.exe"), "/reference:" + str(fx / "WPF/PresentationFramework.dll"),
                   "/reference:" + str(fx / "WPF/PresentationCore.dll"), "/reference:" + str(fx / "System.Xaml.dll"),
                   "/reference:" + str(fx / "WPF/WindowsBase.dll"),
                   "/reference:" + str(fx / "System.IO.Compression.dll"), "/reference:" + str(fx / "System.Web.Extensions.dll"),
                   str(src), str(ROOT / "desktop/UpdateSwap.cs"), str(ROOT / "desktop/UpdateFeed.cs")]
            subprocess.run(cmd, check=True, timeout=30)
        cls.old = cls.base / "1.0.0/XiaobaDesktop.exe"
        cls.new = cls.base / "1.1.0/XiaobaDesktop.exe"
        cls.preview = cls.base / "2.0.0-preview.1/XiaobaDesktop.exe"
        cls.stable = cls.base / "2.0.0/XiaobaDesktop.exe"

    def exercise(self, mode, candidate, code=0, digest=None, restart=None, installed=None):
        folder = self.base / (self._testMethodName + " [桌宠]")
        folder.mkdir()
        target = folder / "XiaobaDesktop.exe"
        installed = installed or self.old
        shutil.copyfile(installed, target)
        shutil.copyfile(candidate, folder / "candidate")
        if mode == "rollback":
            (folder / "fail-start").touch()
        sha = digest or hashlib.sha256(candidate.read_bytes()).hexdigest()
        result = subprocess.run([str(target), mode, sha], cwd=folder, timeout=30)
        self.assertEqual(result.returncode, code)
        if restart:
            for _ in range(200):
                if (folder / "started").exists() and not list(folder.glob("*.apply.exe")):
                    break
                time.sleep(.05)
            self.assertEqual((folder / "started").read_text(), restart)
            self.assertFalse(list(folder.glob("*.apply.exe")))
        else:
            self.assertFalse((folder / "started").exists())
        expected = candidate if mode == "update" else installed
        self.assertEqual(target.read_bytes(), expected.read_bytes())
        self.assertFalse(list(folder.glob("*.bak")))
        self.assertFalse(list(folder.glob("*.new")))

    def test_update_and_restart(self):
        self.exercise("update", self.new, restart="--updated 1.1.0.0")

    def test_rollback_on_failed_start(self):
        self.exercise("rollback", self.new, restart="--restored 1.0.0.0")

    def test_cancel_before_exit_keeps_app(self):
        self.exercise("cancel", self.new)

    def test_reject_reinstall(self):
        self.exercise("same", self.old, code=3)

    def test_preview_to_same_number_stable(self):
        self.exercise("update", self.stable, installed=self.preview, restart="--updated 2.0.0.0")

    def test_failed_same_number_update_restores_preview_bytes(self):
        self.exercise("rollback", self.stable, installed=self.preview, restart="--restored 2.0.0.0")

    def test_reject_same_number_preview_candidate(self):
        self.exercise("invalid", self.preview, installed=self.stable, code=3)

    def test_reject_higher_number_preview_candidate(self):
        self.exercise("invalid", self.preview, installed=self.new, code=3)

    def test_reject_preview_reinstall(self):
        self.exercise("invalid", self.preview, installed=self.preview, code=3)

    def test_preview_cannot_downgrade(self):
        self.exercise("invalid", self.new, installed=self.preview, code=3)

    def test_invalid_preview_marker_does_not_enable_reinstall(self):
        malformed = self.base / "2.0.0-preview.01/XiaobaDesktop.exe"
        self.exercise("invalid", self.stable, installed=malformed, code=3)

    def test_reject_wrong_digest(self):
        self.exercise("invalid", self.new, code=3, digest="0"*64)

    def test_modified_after_prepare_restarts_old_build(self):
        self.exercise("changed", self.new, restart="--restored 1.0.0.0")
