"""Executable snapshot tests: valid archive and fail-closed inventory/blob/path cases."""
import subprocess
import tempfile
import unittest
import zipfile
from pathlib import Path
from verify_release_snapshot import verify


class SnapshotTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.repo = self.root / 'repo'
        self.repo.mkdir()
        self.git('init', '-q')
        self.git('config', 'core.autocrlf', 'false')
        (self.repo / 'file.txt').write_bytes(b'original\r\n')
        (self.repo / 'nested').mkdir()
        (self.repo / 'nested' / 'file.txt').write_bytes(b'other')
        self.git('add', '.')
        self.git('-c', 'user.name=Test', '-c', 'user.email=test@example.invalid', 'commit', '-qm', 'test')
        self.archive = self.root / 'source.zip'
        self.git('archive', '--format=zip', '--prefix=VisualReports/', f'--output={self.archive}', 'HEAD')
        self.dest = self.root / 'work'
        self.dest.mkdir()
        self.manifest = self.dest / 'manifest.csv'

    def git(self, *args):
        subprocess.run(['git', '-C', str(self.repo), *args], check=True, stdout=subprocess.PIPE)

    def rewrite(self, entries):
        with zipfile.ZipFile(self.archive, 'w') as z:
            for name, content in entries:
                z.writestr(name, content)

    def check(self):
        verify(self.repo, 'HEAD', self.archive, self.dest, self.manifest)

    def fail(self):
        with self.assertRaises(ValueError):
            self.check()
        self.assertFalse((self.dest / 'VisualReports').exists())

    def test_exact(self):
        self.check()
        self.assertEqual((self.dest / 'VisualReports/file.txt').read_bytes(), b'original\r\n')
        self.assertEqual(len(self.manifest.read_text().splitlines()), 3)

    def test_dirty_worktree_not_exported(self):
        (self.repo / 'file.txt').write_text('dirty')
        self.check()
        self.assertEqual((self.dest / 'VisualReports/file.txt').read_bytes(), b'original\r\n')

    def test_changed_blob(self):
        self.rewrite([('VisualReports/file.txt', b'bad'), ('VisualReports/nested/file.txt', b'other')])
        self.fail()

    def test_missing_file(self):
        self.rewrite([('VisualReports/file.txt', b'original\r\n')])
        self.fail()

    def test_extra_file(self):
        with zipfile.ZipFile(self.archive, 'a') as z:
            z.writestr('VisualReports/extra.txt', b'extra')
        self.fail()

    def test_case_collision(self):
        with zipfile.ZipFile(self.archive, 'a') as z:
            z.writestr('VisualReports/FILE.txt', b'extra')
        self.fail()

    def test_traversal(self):
        with zipfile.ZipFile(self.archive, 'a') as z:
            z.writestr('VisualReports/../outside.txt', b'extra')
        self.fail()

    def test_existing_destination(self):
        (self.dest / 'VisualReports').mkdir()
        with self.assertRaises(ValueError):
            self.check()


if __name__ == '__main__':
    unittest.main(verbosity=2)
