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
STYLE = "room-style.txt"
SOUVENIR = "room-souvenir.txt"
MEMORY = ["room-nature.json", "room-habits.txt", "room-sketches.txt"]
LOOK = b"1|32221"
LAYOUT = b"2|32221|-36,-36|-407,23|155,-39|492,128|174,86|-164,-54|350,91"
PWSH = shutil.which("pwsh.exe") or "powershell.exe"


def package(files, suffix=b"", version=None):
    styled = STYLE in files
    raw = version or (b"XIAOBA02" if styled else b"XIAOBA01")
    names = [*FILES, STYLE] if styled else list(FILES)
    if SOUVENIR in files:
        raw = version or b"XIAOBA04"
        names = [*FILES, STYLE, *MEMORY, SOUVENIR]
    for name in names:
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

    def transfer(self, action, ok=True, shell="powershell.exe", path=None, memories=False):
        # Match test_runtime.py. The policy flag is scoped to this disposable test process.
        proc = subprocess.run([shell, "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                               "-File", self.script,
                               "-Action", action, "-Path", path or self.pack] + (["-IncludeMemories"] if memories else []),
                              capture_output=True, timeout=30, cwd=self.base)
        self.assertEqual(proc.returncode, 0 if ok else 1, (proc.stdout, proc.stderr.decode(errors="replace")))

    def test_private_progress_requires_consent_both_directions(self):
        files = {"room-habits.txt": b"2|1|||20261228,12,9,1||20261229,11100001110000",
                 "room-sketches.txt": b"1|2026122901|2026122860",
                 "room-nature.json": encode(dict(Version=1, ActiveDays=1, Totals=[1, 1, 0], Recent=[[700003, 3]]))}
        (self.home / "room.json").write_bytes(encode(ROOM))
        for name, content in files.items():
            (self.home / name).write_bytes(content)
        ordinary = self.base / "ordinary.xiaoba"
        self.transfer("Export", path=ordinary)
        self.assertTrue(ordinary.read_bytes().startswith(b"XIAOBA01"))
        self.transfer("Export", memories=True)
        self.assertTrue(self.pack.read_bytes().startswith(b"XIAOBA03"))
        for name in files:
            (self.home / name).unlink()
        self.transfer("Import")
        self.assertFalse(any((self.home / name).exists() for name in files))
        (self.home / "room-habits.txt").write_bytes(b"2|0||||")
        self.transfer("Import", memories=True)
        files["room-habits.txt"] = files["room-habits.txt"].replace(b"2|1|", b"2|0|")
        self.transfer("Import", path=ordinary)
        for name, content in files.items():
            self.assertEqual((self.home / name).read_bytes(), content)

    def test_invalid_memories_cannot_replace_data(self):
        for name, value in [("room-sketches.txt", b"1|2026023000"), ("room-habits.txt", b"2|1|||20261228,0,2,1|"),
                            ("room-nature.json", encode(dict(Version=1, ActiveDays=1, Totals=[0,0,0], Recent=[[700001,7]])))]:
            (self.home / name).write_bytes(value)
            self.transfer("Export", ok=False, memories=True)
            self.assertFalse(self.pack.exists())
            (self.home / name).unlink()

    def test_souvenir_choices_and_legacy_backups(self):
        local = self.home / SOUVENIR
        pages = self.home / "room-sketches.txt"
        local.write_bytes(b"1|101")
        pages.write_bytes(b"1|2026122901")
        ordinary = self.base / "decor.xiaoba"
        self.transfer("Export", path=ordinary)
        self.assertEqual(ordinary.read_bytes(), package({SOUVENIR: local.read_bytes()}))
        self.transfer("Export", memories=True)
        self.assertEqual(self.pack.read_bytes(), package({SOUVENIR: local.read_bytes(), pages.name: pages.read_bytes()}))
        local.unlink()
        pages.unlink()
        self.transfer("Import", shell=PWSH)
        self.assertEqual(local.read_bytes(), b"1|101")
        self.assertFalse(pages.exists())
        self.transfer("Import", memories=True)
        self.assertEqual(pages.read_bytes(), b"1|2026122901")
        self.pack.write_bytes(package({STYLE: LOOK}))
        self.transfer("Import")
        self.assertEqual(local.read_bytes(), b"1|101")
        self.assertIn(ordinary.read_bytes(), [p.read_bytes() for p in self.home.glob("before-import-*.xiaoba")])

    def test_invalid_souvenir_never_replaces_earlier_entries(self):
        local = self.home / SOUVENIR
        local.write_bytes(b"1|011")
        for raw in (b"2|111", b"1|1", b"1|112", b"1|111\n"):
            self.pack.write_bytes(package({STYLE: LOOK, SOUVENIR: raw}))
            self.transfer("Import", False)
            self.assertEqual(list(self.home.iterdir()), [local])
            self.assertEqual(local.read_bytes(), b"1|011")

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
        self.transfer("Import", shell=PWSH)
        self.assertEqual({name: (self.home / name).read_bytes() for name in FILES}, FILES)
        before, = self.home.glob("before-import-*.xiaoba")
        self.assertEqual(before.read_bytes(), package({local.name: b"5"}))
        self.transfer("Import", path=before)
        self.assertEqual(local.read_bytes(), b"5")
        self.assertEqual((self.home / "shoal.json").read_bytes(), FILES["shoal.json"])
        self.assertEqual(private.read_bytes(), b"not for transfer")

    def test_style_roundtrip_and_legacy_restore(self):
        contents = {**FILES, STYLE: LOOK}
        for name, data in contents.items():
            (self.home / name).write_bytes(data)
        self.transfer("Export", shell=PWSH)
        self.assertEqual(self.pack.read_bytes(), package(contents))
        for name in contents:
            (self.home / name).unlink()
        self.transfer("Import")
        self.assertEqual({name: (self.home / name).read_bytes() for name in contents}, contents)

        # A five-slot package changes only its populated slots. Back up the
        # entire local profile, including the style that came from v2.
        self.pack.write_bytes(package({"room-ribbon.txt": b"0"}))
        self.transfer("Import", shell=PWSH)
        before, = self.home.glob("before-import-*.xiaoba")
        self.assertEqual(before.read_bytes(), package(contents))
        self.assertEqual((self.home / STYLE).read_bytes(), LOOK)
        self.assertEqual((self.home / "room-ribbon.txt").read_bytes(), b"0")

        self.pack.write_bytes(package({STYLE: b"1|00000"}))
        self.transfer("Import")
        self.assertEqual((self.home / STYLE).read_bytes(), b"1|00000")
        self.assertEqual((self.home / "room-ribbon.txt").read_bytes(), b"0")
        self.assertEqual((self.home / "room.json").read_bytes(), FILES["room.json"])

    def test_furniture_layout_and_previews(self):
        local = self.home / STYLE
        local.write_bytes(LAYOUT)
        self.transfer("Export")
        self.assertEqual(self.pack.read_bytes(), package({STYLE: LAYOUT}))
        local.write_bytes(LOOK)
        self.transfer("Import", shell=PWSH)
        self.assertEqual(local.read_bytes(), LAYOUT)
        before, = self.home.glob("before-import-*.xiaoba")
        self.assertEqual(before.read_bytes(), package({STYLE: LOOK}))

        # A five-slot archive leaves the layout intact and backs up its exact bytes.
        self.pack.write_bytes(package({"room-ribbon.txt": b"1"}))
        self.transfer("Import")
        self.assertEqual(local.read_bytes(), LAYOUT)
        self.assertIn(package({STYLE: LAYOUT}), [p.read_bytes() for p in self.home.glob("before-import-*.xiaoba")])
        for data in (b"2|00000|407,23|0,-35|-350,34|-420,-60|-560,80|180,0|-194,-98",
                     b"2|11110|448,-36|0,0|0,0|28,123|445,-68|0,0|0,0"):
            self.pack.write_bytes(package({STYLE: data}))
            self.transfer("Import")
            self.assertEqual(local.read_bytes(), data)

    def test_style_reject_invalid(self):
        local = self.home / STYLE
        local.write_bytes(LOOK)
        # These packages have a valid digest. Reject malformed contents before
        # making a backup or modifying any earlier slot.
        bad = [package({"room-ribbon.txt": b"1", STYLE: value}) for value in (
            b"2|00000", b"1|40000", b"1|03000", b"1|00300", b"1|00030", b"1|00002",
            b"1|123", b"1|0000\n", b"1|0000\xff", b"\xef\xbb\xbf"+LOOK,
            LAYOUT[:-7], LAYOUT+b"|0,0", LAYOUT+b"\n", LAYOUT.replace(b"32221", b"30221"),
            LAYOUT.replace(b"32221", b"32121"), LAYOUT.replace(b"32221", b"32201"),
            LAYOUT.replace(b"-407", b"-408"), LAYOUT.replace(b"-39", b"-40"),
            LAYOUT.replace(b"-54", b"1"), LAYOUT.replace(b"350", b"351"),
            LAYOUT.replace(b"91", b"+1"), LAYOUT.replace(b"91", b"01"),
            LAYOUT.replace(b"91", b"1.2"), LAYOUT.replace(b"91", b"-0"))]
        bad.extend([package({STYLE: LOOK}, version=b"XIAOBA01"),
                    package(FILES, version=b"XIAOBA02"),
                    package({STYLE: LOOK}, version=b"XIAOBA03"),
                    package({STYLE: LOOK}, suffix=b"\x00")])
        for index, raw in enumerate(bad):
            with self.subTest(index=index):
                self.pack.write_bytes(raw)
                self.transfer("Import", False, shell=PWSH if index % 2 else "powershell.exe")
                self.assertEqual(list(self.home.iterdir()), [local])
                self.assertEqual(local.read_bytes(), LOOK)
        self.pack.unlink()
        local.write_bytes(b"1|00003")
        self.transfer("Export", False)
        self.assertFalse(self.pack.exists())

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
        self.pack.write_bytes(package({**FILES, STYLE: LOOK}))
        local = self.home / "room.json"
        original = encode(dict(ROOM, Nickname="旧名"))
        local.write_bytes(original)
        style = self.home / STYLE
        style.write_bytes(b"1|10110")
        marker = "$done.Push($key)"
        self.assertEqual(self.src.count(marker), 1)
        self.script.write_text(self.src.replace(marker, marker + "\nif ($done.Count -eq 6) { throw 'stop' }"),
                               encoding="utf-8-sig")
        self.transfer("Import", False)
        before, = self.home.glob("before-import-*.xiaoba")
        self.assertEqual(set(self.home.iterdir()), {before, local, style})
        self.assertEqual(local.read_bytes(), original)
        self.assertEqual(style.read_bytes(), b"1|10110")
        self.assertEqual(before.read_bytes(), package({local.name: original, STYLE: b"1|10110"}))

    def test_rollback_failure_keeps_recovery_copy(self):
        style = self.home / STYLE
        style.write_bytes(b"1|00000")
        self.pack.write_bytes(package({"room-ribbon.txt": b"1", STYLE: LOOK}))
        marker = "$done.Push($key)"
        rollback = '[IO.File]::Replace("$file.$id.old",$file,"$file.$id.tmp")'
        self.assertEqual(self.src.count(rollback), 1)
        fault = self.src.replace(marker, marker + "\nif ($done.Count -eq 2) { throw 'stop' }")
        fault = fault.replace(rollback, "throw 'blocked'")
        self.script.write_text(fault, encoding="utf-8-sig")
        self.transfer("Import", False, shell=PWSH)
        before, = self.home.glob("before-import-*.xiaoba")
        old, = self.home.glob(STYLE+".*.old")
        self.assertEqual(set(self.home.iterdir()), {before, style, old})
        self.assertEqual(before.read_bytes(), package({STYLE: b"1|00000"}))
        self.assertEqual(old.read_bytes(), b"1|00000")
        self.assertEqual(style.read_bytes(), LOOK)
        self.script.write_text(self.src, encoding="utf-8-sig")
        self.transfer("Import", path=before)
        self.assertEqual(style.read_bytes(), b"1|00000")
