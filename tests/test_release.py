"""Verify package gates without writing a release or touching a user profile."""
import json
import unittest

from work import release


class ReleaseVersionTests(unittest.TestCase):
    numeric = ('[assembly: AssemblyVersion("2.0.0.0")]\n'
               '[assembly: AssemblyFileVersion("2.0.0.0")]\n')
    preview = '[assembly: AssemblyInformationalVersion("2.0.0-preview.1")]\n'

    def test_stable_with_or_without_informational_version(self):
        for info in ("", '[assembly: AssemblyInformationalVersion("2.0.0")]'):
            source = self.numeric + info
            self.assertEqual(release.release_version(source, "v2.0.0"), "2.0.0")
            with self.assertRaisesRegex(SystemExit, "Tag"):
                release.release_version(source, "v2.0.0-preview.1")

    def test_preview_requires_the_exact_tag_when_supplied(self):
        source = self.numeric + self.preview
        for tag in (None, "v2.0.0-preview.1"):
            self.assertEqual(release.release_version(source, tag), "2.0.0-preview.1")
        for tag in ("", "v2.0.0", "v2.0.0-preview.2", "2.0.0-preview.1", "v2.0.0-preview.1/extra"):
            with self.subTest(tag=tag), self.assertRaisesRegex(SystemExit, "Tag"):
                release.release_version(source, tag)

    def test_invalid_information_never_falls_back_to_stable(self):
        for value in ("", "2.0.1", "1.7.0-preview.1", "2.0.0-beta.1", "2.0.0-preview",
                      "2.0.0-preview.0", "2.0.0-preview.01", "2.0.0-preview.1+build"):
            info = self.preview.replace("2.0.0-preview.1", value)
            with self.subTest(value=value), self.assertRaisesRegex(SystemExit, "InformationalVersion"):
                release.release_version(self.numeric + info, None)
        for info in (self.preview * 2, '[assembly: AssemblyInformationalVersion(VersionString)]'):
            with self.assertRaisesRegex(SystemExit, "InformationalVersion"):
                release.release_version(self.numeric + info, "v2.0.0")

    def test_preview_still_checks_numeric_file_version(self):
        source = self.numeric.replace('FileVersion("2.0.0.0")', 'FileVersion("1.7.0.0")')
        with self.assertRaisesRegex(SystemExit, "FileVersion"):
            release.release_version(source + self.preview, "v2.0.0-preview.1")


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
