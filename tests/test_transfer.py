"""Run a private copy of the progress transfer tool, never the user's pet."""
from datetime import date
import ctypes
import hashlib
import json
from pathlib import Path
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest
import uuid


SOURCE = Path(__file__).resolve().parents[1] / "desktop/Transfer-Xiaoba.ps1"
ROOM = {"Version": 1, "Nickname": "小巴", "Rug": 2, "Visits": [{"Day": 700000, "Events": 7}],
        "Days": [{"TotalDays": 1, "FocusMinutes": 9, "Species": 4}]}
FISH = {"Counts": [1, 0, 0, 0, 0, 0], "BestCm": [11, 0, 0, 0, 0, 0]}
SHOAL = {"Version": 1, "Daily": date(2026, 12, 29).toordinal()-1,
         "DailyTaps": [13, 21, 7, 2, 2, 2, 27, 22, 21, 8], "DailyUndo": False,
         "Free": 981, "FreeTaps": [], "FreeUndo": True, "DayBest": 660, "FreeBest": 2,
         "Starfish": True}


def encode(data):
    return json.dumps(data, ensure_ascii=False, separators=(",", ":")).encode()


FILES = {"room.json": encode(ROOM), "fishing.json": encode(FISH), "shoal.json": encode(SHOAL),
         "room-star-best.txt": b"99", "room-ribbon.txt": b"1"}


def package(files, suffix=b""):
    raw = b"XIAOBA01"
    for name in FILES:
        data = files.get(name, b"")
        raw += struct.pack("<i", len(data)) + data
    raw += suffix
    return raw + hashlib.sha256(raw).digest()


@unittest.skipUnless(sys.platform == "win32", "Windows PowerShell")
class TransferTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(prefix="xiaoba-transfer-", dir=SOURCE.parents[1])
        self.addCleanup(temp.cleanup)
        self.base = Path(temp.name).resolve()
        self.home = self.base / "profile[1]"
        self.home.mkdir()
        self.script = self.base / SOURCE.name
        self.pack = self.base / "我的小巴[1].xiaoba"
        src = SOURCE.read_text(encoding="utf-8-sig")
        self.assertTrue(SOURCE.read_bytes().startswith(b"\xef\xbb\xbf"))
        profile = "[IO.Path]::Combine([Environment]::GetFolderPath('LocalApplicationData'), 'XiaobaDesktop')"
        channel = r"'Local\XiaobaDesktop-' + [Security.Principal.WindowsIdentity]::GetCurrent().User.Value"
        self.assertEqual(src.count(profile), 1)
        self.assertEqual(src.count(channel), 1)
        src = src.replace(profile, "[IO.Path]::Combine($PSScriptRoot, 'profile[1]')")
        self.channel = rf"Local\XiaobaTransferTest-{uuid.uuid4().hex}"
        self.src = src.replace(channel, f"'{self.channel}'")
        self.script.write_text(self.src, encoding="utf-8-sig")

    def transfer(self, action, ok=True, shell="powershell.exe", path=None):
        # Match test_runtime.py. The policy flag is scoped to this disposable test process.
        proc = subprocess.run([shell, "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                               "-File", self.script,
                               "-Action", action, "-Path", path or self.pack],
                              capture_output=True, timeout=30, cwd=self.base)
        self.assertEqual(proc.returncode, 0 if ok else 1, (proc.stdout, proc.stderr.decode(errors="replace")))

    def test_busy_and_fresh_profile(self):
        self.home.rmdir()
        self.pack.write_bytes(package({"room-ribbon.txt": b"0"}))
        kernel = ctypes.WinDLL("kernel32", use_last_error=True)
        kernel.CreateMutexW.restype = ctypes.c_void_p
        handle = ctypes.c_void_p(kernel.CreateMutexW(None, True, self.channel))
        self.assertTrue(handle)
        try:
            self.transfer("Import", False)
            self.assertFalse(self.home.exists())
        finally:
            kernel.ReleaseMutex(handle)
            kernel.CloseHandle(handle)
        self.transfer("Import")
        self.assertEqual((self.home / "room-ribbon.txt").read_bytes(), b"0")

    def test_refuse_indirect_targets(self):
        self.pack.write_bytes(package(FILES))
        self.transfer("Import", False, path=self.base / "profile[1]" / ".." / self.pack.name)
        self.assertEqual(list(self.home.iterdir()), [])
        # Synthesize the attribute on the private profile. Sandboxes can prohibit junction creation.
        probe = "[IO.File]::GetAttributes($part)"
        self.assertEqual(self.src.count(probe), 1)
        fake = f"$(if ($part -eq $profileDir) {{ [IO.FileAttributes]::ReparsePoint }} else {{ {probe} }})"
        self.script.write_text(self.src.replace(probe, fake), encoding="utf-8-sig")
        self.transfer("Import", False)
        self.assertEqual(list(self.home.iterdir()), [])

    def test_transfer(self):
        for name, data in FILES.items():
            (self.home / name).write_bytes(data)
        private = self.home / "companion.json"
        private.write_bytes(b"not for transfer")
        self.transfer("Export")
        self.assertEqual(self.pack.read_bytes(), package(FILES))
        self.transfer("Export", False)
        self.assertEqual(self.pack.read_bytes(), package(FILES))
        for name in FILES:
            (self.home / name).unlink()
        local = self.home / "room-star-best.txt"
        local.write_bytes(b"5")
        self.transfer("Import", shell=shutil.which("pwsh.exe") or "powershell.exe")
        self.assertEqual({name: (self.home / name).read_bytes() for name in FILES}, FILES)
        before, = self.home.glob("before-import-*.xiaoba")
        self.assertEqual(before.read_bytes(), package({local.name: b"5"}))
        self.transfer("Import", path=before)
        self.assertEqual(local.read_bytes(), b"5")
        self.assertEqual((self.home / "shoal.json").read_bytes(), FILES["shoal.json"])
        self.assertEqual(private.read_bytes(), b"not for transfer")

    def test_reject_invalid(self):
        local = self.home / "room-ribbon.txt"
        local.write_bytes(b"0")
        bad = [package(FILES)[:-1], package(FILES, b"unrecognized"), package({}),
               package({"room-star-best.txt": b"01"}), package({"room-ribbon.txt": b"2"}),
               package({"room.json": encode(dict(ROOM, Messages=[]))}),
               package({"fishing.json": encode(dict(FISH, Counts=[0]*6))}),
               package({"shoal.json": encode(dict(SHOAL, DailyTaps=[0]))}),
               package({"shoal.json": b" "*4097})]
        for raw in bad:
            self.pack.write_bytes(raw)
            self.transfer("Import", False)
            self.assertEqual(list(self.home.iterdir()), [local])
            self.assertEqual(local.read_bytes(), b"0")

    def test_rollback(self):
        self.pack.write_bytes(package(FILES))
        local = self.home / "room.json"
        original = encode(dict(ROOM, Nickname="旧名"))
        local.write_bytes(original)
        marker = "$done.Push($key)"
        self.assertEqual(self.src.count(marker), 1)
        self.script.write_text(self.src.replace(marker, marker + "\nif ($done.Count -eq 2) { throw 'stop' }"),
                               encoding="utf-8-sig")
        self.transfer("Import", False)
        before, = self.home.glob("before-import-*.xiaoba")
        self.assertEqual(set(self.home.iterdir()), {before, local})
        self.assertEqual(local.read_bytes(), original)
        self.assertEqual(before.read_bytes(), package({local.name: original}))
