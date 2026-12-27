"""Run the installer against isolated homes, never the user's Codex settings."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import tomllib
import unittest

ROOT = Path(__file__).resolve().parents[1]
SHELL = os.environ.get('XIAOBA_TEST_POWERSHELL', 'powershell.exe')


class InstallTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(prefix='xiaoba-')
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.package = self.root / 'package'
        self.package.mkdir()
        shutil.copy2(ROOT / 'work' / '安装小巴.ps1', self.package / 'install.ps1')
        shutil.copy2(ROOT / 'work' / 'Update-XiaobaConfig.ps1', self.package)
        shutil.copytree(ROOT / 'work/xiaoba/native', self.package / 'xiaoba/native')
        self.home = self.root / 'home with spaces'
        self.home.mkdir()
        self.config = self.home / 'config.toml'

    def install(self, *, relative=False, success=True, error=None):
        env = os.environ.copy()
        env['CODEX_HOME'] = self.home.name if relative else str(self.home)
        result = subprocess.run(
            [SHELL, '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', str(self.package / 'install.ps1')],
            cwd=self.root, env=env, capture_output=True, timeout=30,
        )
        if success:
            self.assertEqual(result.returncode, 0, result.stderr.decode(errors='replace'))
        else:
            self.assertNotEqual(result.returncode, 0)
            self.assertIn(error.encode('ascii'), result.stderr)
        return result

    def check(self, original, *, relative=False):
        if original is not None:
            self.config.write_bytes(original.encode('utf-8'))
        self.install(relative=relative)
        written = self.config.read_bytes()
        parsed = tomllib.loads(written.decode('utf-8-sig'))
        self.assertEqual(parsed['desktop']['selected-avatar-id'], 'xiaoba')
        self.assertIs(parsed['desktop']['avatar-overlay-pet-visible'], True)
        backup = self.home / 'config.before-xiaoba.toml'
        if original is not None:
            self.assertEqual(backup.read_bytes(), original.encode('utf-8'))
        else:
            self.assertFalse(backup.exists())
        copied = self.home / 'pets/xiaoba'
        self.assertEqual((copied / 'spritesheet.webp').read_bytes(), (self.package / 'xiaoba/native/spritesheet.webp').read_bytes())
        manifest = json.loads((copied / 'pet.json').read_text(encoding='utf-8'))
        self.assertEqual(manifest['name'], '小巴桌宠 · Xiaoba')
        self.assertEqual(manifest['id'], 'xiaoba')
        self.install(relative=relative)
        self.assertEqual(self.config.read_bytes(), written, 'Reinstall must leave config bytes unchanged')
        if original is not None:
            self.assertEqual(backup.read_bytes(), original.encode('utf-8'))
        else:
            self.assertFalse(backup.exists(), 'Reinstall must not back up the generated config')
        return parsed

    def test_new_home(self):
        self.check(None)

    def test_empty_config(self):
        self.check('')

    def test_header_at_end_of_file(self):
        self.check('[desktop]')

    def test_commented_header_and_quoted_keys(self):
        parsed = self.check('[desktop] # personal\n  "selected-avatar-id" = "codex"\n  \'avatar-overlay-pet-visible\' = false\n\n[other]\nselected-avatar-id = "leave me"\n')
        self.assertEqual(parsed['other']['selected-avatar-id'], 'leave me')

    def test_quoted_table_and_crlf(self):
        self.check('["desktop"] # note\r\nselected-avatar-id = "codex"\r\n')
        self.assertNotIn(b'\n', self.config.read_bytes().replace(b'\r\n', b''))

    def test_utf8_bom_and_literal_home_path(self):
        self.home = self.root / '我的 [home]'
        self.home.mkdir()
        self.config = self.home / 'config.toml'
        parsed = self.check('\ufefftitle = "小巴"\n[desktop]\n')
        self.assertEqual(parsed['title'], '小巴')
        self.assertTrue(self.config.read_bytes().startswith(b'\xef\xbb\xbf'))

    def test_exact_keys_and_mixed_newlines(self):
        original = (
            '["desk\u00adtop"]\nselected-avatar-id = "other"\r\n'
            '[desktop]\r\n"selected-avatar-\u00adid" = "keep"\n'
        )
        parsed = self.check(original)
        self.assertEqual(parsed['desk\u00adtop']['selected-avatar-id'], 'other')
        self.assertEqual(parsed['desktop']['selected-avatar-\u00adid'], 'keep')
        self.assertTrue(self.config.read_bytes().startswith(original.encode('utf-8')))

    def test_quoted_paths_sibling_tables_and_comment_quotes(self):
        original = (
            '["C:\\\\Users\\\\Alice"]\nvalue = 1\n["other\\u0031"]\nvalue = 2\n'
            '[desktop]\nselected-avatar-id = "old" # """ only a comment\n'
            'avatar-overlay-pet-visible = false # \'\'\' also a comment\n'
            '[desktop."selected-avatar-id.child"]\nvalue = 3\n'
            '[[desktop.profiles]]\nselected-avatar-id = "other"\n'
        )
        parsed = self.check(original)
        self.assertEqual(parsed[r'C:\Users\Alice']['value'], 1)
        self.assertEqual(parsed['other1']['value'], 2)
        self.assertEqual(parsed['desktop']['selected-avatar-id.child']['value'], 3)
        self.assertEqual(parsed['desktop']['profiles'][0]['selected-avatar-id'], 'other')
        self.assertIn('# """ only a comment', self.config.read_text(encoding='utf-8'))
        self.assertIn("# ''' also a comment", self.config.read_text(encoding='utf-8'))

    def test_value_case_and_inline_comment(self):
        self.check('[desktop]\nselected-avatar-id = "XIAOBA" # keep comment\navatar-overlay-pet-visible = true\n')
        self.assertIn('# keep comment', self.config.read_text())

    def test_multiline_string_with_fake_desktop(self):
        original = 'note = """\n[desktop]\nselected-avatar-id = \\"not a setting\\"\n"""\n[desktop] # real table\n'
        before = tomllib.loads(original)
        parsed = self.check(original)
        self.assertEqual(parsed['note'], before['note'])

    def test_comments_and_literal_multiline(self):
        original = '# """ in comment\nnote = \'\'\'\n[desktop]\n\'\'\'\n[\'desktop\']\n'
        self.assertEqual(self.check(original)['note'], tomllib.loads(original)['note'])

    def test_relative_codex_home(self):
        self.check('[desktop]\n', relative=True)

    def test_nested_arrays_are_not_sections(self):
        value = '[desktop]\nmatrix = [\n  [1, 2], # ]\n  [3, 4],\n]\nselected-avatar-id = "codex"\navatar-overlay-pet-visible = false\n'
        self.assertEqual(self.check(value)['desktop']['matrix'], [[1, 2], [3, 4]])

    def test_escape_and_unbalanced_input_fail_closed(self):
        for s, msg in [(r'["de\u0073ktop"]', 'Unsupported escaped TOML'),
                       ('[desktop]\ntable = [', 'Unbalanced TOML')]:
            self.config.write_bytes(s.encode())
            self.install(success=False, error=msg)
            self.assertEqual(self.config.read_bytes(), s.encode())
            self.assertFalse((self.home / 'pets').exists())

    def test_conflicting_desktop_paths_keep_previous_install(self):
        target = self.home / 'pets/xiaoba'
        target.mkdir(parents=True)
        (target / 'pet.json').write_bytes(b'previous manifest')
        (target / 'spritesheet.webp').write_bytes(b'previous sprite')
        for original, message in [
            ('[[desktop]]\nname = "other"', 'array of tables'),
            ('[[ "desktop" ]]', 'array of tables'),
            ('[desktop]\nselected-avatar-id.child = 1', 'Conflicting desktop setting'),
            ('[desktop]\nselected-avatar-id = { child = 1 }', 'Conflicting desktop setting'),
            ('[desktop]\navatar-overlay-pet-visible = [true]', 'Conflicting desktop setting'),
            ("['desktop']\n'avatar-overlay-pet-visible' . child = true", 'Conflicting desktop setting'),
            ('[desktop.avatar-overlay-pet-visible]\nvalue = true', 'Conflicting desktop setting'),
            ('[[ "desktop" . "selected-avatar-id" . nested ]]', 'Conflicting desktop setting'),
            (r'[desktop."selected-avatar-\U00000069d"]', 'Unsupported escaped TOML'),
            ('[desktop]\nselected-avatar-id = """old\nvalue"""', 'Unsupported multiline desktop'),
        ]:
            with self.subTest(original=original):
                tomllib.loads(original)  # These inputs are valid TOML before installation.
                self.config.write_bytes(original.encode('utf-8'))
                self.install(success=False, error=message)
                self.assertEqual(self.config.read_bytes(), original.encode('utf-8'))
                self.assertEqual((target / 'pet.json').read_bytes(), b'previous manifest')
                self.assertEqual((target / 'spritesheet.webp').read_bytes(), b'previous sprite')
                self.assertFalse((self.home / 'config.before-xiaoba.toml').exists())

    def test_truncated_atlas_keeps_old_install(self):
        old = self.home / 'pets/xiaoba/spritesheet.webp'
        old.parent.mkdir(parents=True)
        old.write_bytes(b'previous')
        (self.package / 'xiaoba/native/spritesheet.webp').write_bytes(b'')
        self.install(success=False, error='Unexpected sprite checksum')
        self.assertEqual(old.read_bytes(), b'previous')
        self.assertFalse(self.config.exists())

    def test_partial_swap_rolls_back_sprite(self):
        old = self.home / 'pets/xiaoba/spritesheet.webp'
        old.parent.mkdir(parents=True)
        old.write_bytes(b'previous')
        (old.parent / 'pet.json').mkdir()
        self.config.write_bytes(b'[desktop]\n')
        self.install(success=False, error='Move')
        self.assertEqual(old.read_bytes(), b'previous')
        self.assertEqual(self.config.read_bytes(), b'[desktop]\n')
        self.assertFalse((self.home / 'config.before-xiaoba.toml').exists())
        self.assertFalse(list(old.parent.glob('*.tmp')))

    def test_backup_failure_rolls_back_all_swaps(self):
        old = self.home / 'pets/xiaoba/pet.json'
        old.parent.mkdir(parents=True)
        old.write_bytes(b'previous manifest')
        self.config.write_bytes(b'[desktop]\n')
        (self.home / 'config.before-xiaoba.toml').mkdir()
        self.install(success=False, error='Copy')
        self.assertEqual(self.config.read_bytes(), b'[desktop]\n')
        self.assertEqual(old.read_bytes(), b'previous manifest')
        self.assertFalse((old.parent / 'spritesheet.webp').exists())
        for suffix in ('*.tmp', '*.bak'):
            self.assertFalse(list(self.home.rglob(suffix)))

    def test_rejects_duplicate_table_before_copying(self):
        original = b'[desktop]\n[desktop]\n'
        self.config.write_bytes(original)
        target = self.home / 'pets/xiaoba'
        target.mkdir(parents=True)
        (target / 'pet.json').write_text('existing pet')
        self.install(success=False, error='Duplicate desktop tables')
        self.assertEqual(self.config.read_bytes(), original)
        self.assertEqual((target / 'pet.json').read_text(), 'existing pet')
        self.assertFalse((self.home / 'config.before-xiaoba.toml').exists())

    def test_rejects_wrong_manifest_before_writing(self):
        manifest = self.package / 'xiaoba/native/pet.json'
        data = json.loads(manifest.read_text(encoding='utf-8'))
        for invalid in [
            dict(data, spritesheetPath='missing.webp'), dict(data, id='XIAOBA'),
            dict(data, spriteVersionNumber='2'), [data],
            dict(data, spritesheetLayout=dict(data['spritesheetLayout'], columns=9)),
            dict(data, lookDirections=data['lookDirections'][:-1]),
        ]:
            with self.subTest(invalid=invalid):
                manifest.write_text(json.dumps(invalid), encoding='utf-8')
                self.install(success=False, error='Invalid Xiaoba pet manifest')
                self.assertFalse(self.config.exists())
                self.assertFalse((self.home / 'pets').exists())

    def test_dotted_desktop_does_not_corrupt_config(self):
        original = b'desktop.selected-avatar-id = "codex"\n'
        self.config.write_bytes(original)
        self.install(success=False, error='Desktop uses root dotted keys')
        self.assertEqual(self.config.read_bytes(), original)
        self.assertFalse((self.home / 'pets').exists())


if __name__ == '__main__':
    unittest.main()
