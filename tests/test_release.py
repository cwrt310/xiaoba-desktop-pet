"""Verify package gates without writing a release or touching a user profile."""
import json
import unittest

from work import release


class ReleaseTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.sheet = (release.NATIVE / "spritesheet.webp").read_bytes()
        cls.metadata = (release.NATIVE / "pet.json").read_bytes()
        cls.installer = (release.ROOT / "work/安装小巴.ps1").read_text(encoding="utf-8-sig")

    def test_native_art_matches_installer(self):
        release.check_native(self.sheet, self.metadata, self.installer)

    def test_gaze_orientation(self):
        meta = json.loads(self.metadata)
        meta["lookDirections"][5]["rowIndex"] = 0
        with self.assertRaisesRegex(SystemExit, "gaze"):
            release.check_native(self.sheet, json.dumps(meta), self.installer)

    def test_incomplete_webp_even_with_matching_checksum(self):
        short = self.sheet[:-10]
        fake = self.installer.replace(release.sha(self.sheet).upper(), release.sha(short).upper())
        with self.assertRaisesRegex(SystemExit, "WebP"):
            release.check_native(short, self.metadata, fake)

    def test_checksum_in_comment_does_not_count(self):
        with self.assertRaisesRegex(SystemExit, "checksum"):
            release.check_native(self.sheet, self.metadata, "# " + release.sha(self.sheet).upper())

    def test_tag_mismatch_stops_before_build(self):
        with self.assertRaisesRegex(SystemExit, "Tag"):
            release.package("v0.0.0-test")
