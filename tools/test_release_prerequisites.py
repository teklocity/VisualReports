"""Offline fixture tests; subprocess mocks do not establish native Inno execution."""
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch
import subprocess
import zipfile
import shutil
import hashlib
from check_release_prerequisites import (
    engine_version, supported, probe_compiler, check_capacity, require_hash,
    choose_compiler, REFERENCE_HASHES, GIB,
)


class PreflightTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.compiler = self.root / 'ISCC.exe'
        self.compiler.write_bytes(b'synthetic compiler bytes; not executable')
        self.evidence = self.root / 'evidence'
        self.evidence.mkdir()

    def process(self, version='6.7.3', code=0):
        return subprocess.CompletedProcess([], code, f'Inno Setup Command-Line Compiler\r\nCompiler engine version: Inno Setup {version}\r\nSuccessful compile\r\n'.encode())

    def test_historical_banner_crlf(self):
        self.assertEqual(engine_version(self.process().stdout.decode()), '6.7.3')

    def test_major_seven_banner_suffix(self):
        self.assertEqual(engine_version('Compiler engine version: Inno Setup 7.1.1 (64-bit)\r\n'), '7.1.1')

    def test_help_banner_not_exact_version(self):
        with self.assertRaises(ValueError): engine_version('Inno Setup 6 Command-Line Compiler\r\n')

    def test_ambiguous_versions_rejected(self):
        with self.assertRaises(ValueError): engine_version('Compiler engine version: Inno Setup 6.7.3\nCompiler engine version: Inno Setup 7.1.1\n')

    def test_default_policy(self):
        self.assertTrue(supported('6.7.3', False))
        self.assertFalse(supported('7.1.1', False))
        self.assertFalse(supported('6.7.4', False))

    def test_explicit_policy(self):
        for v in ('6.3.0', '6.7.3', '7.1.1'): self.assertTrue(supported(v, True))
        for v in ('6.2.9', '5.6.1', '8.0.0'): self.assertFalse(supported(v, True))

    def test_actual_no_output_invocation_shape(self):
        def fake_run(argv, **kwargs):
            self.assertEqual(argv[:2], [str(self.compiler), '/O-'])
            self.assertIn('Output=no', Path(argv[2]).read_text())
            self.assertIn('SignedUninstaller=no', Path(argv[2]).read_text())
            self.assertEqual(kwargs['timeout'], 60)
            return self.process()
        with patch('check_release_prerequisites.subprocess.run', side_effect=fake_run):
            result = probe_compiler(self.compiler, self.evidence, False)
        self.assertEqual(result['Version'], '6.7.3')
        self.assertEqual(result['SHA256'], hashlib.sha256(self.compiler.read_bytes()).hexdigest())
        self.assertTrue((self.evidence/'compiler-probe.log').is_file())

    def test_nonzero_native_exit_rejected(self):
        with patch('check_release_prerequisites.subprocess.run', return_value=self.process(code=2)):
            with self.assertRaises(ValueError): probe_compiler(self.compiler, self.evidence, False)

    def test_no_silent_upgrade(self):
        with patch('check_release_prerequisites.subprocess.run', return_value=self.process('7.1.1')):
            with self.assertRaises(ValueError): probe_compiler(self.compiler, self.evidence, False)
            self.assertEqual(probe_compiler(self.compiler, self.evidence, True)['Version'], '7.1.1')

    def test_unexpected_exe_rejected(self):
        def fake_run(argv, **kwargs):
            (Path(kwargs['cwd'])/'unexpected.exe').write_bytes(b'fixture')
            return self.process()
        with patch('check_release_prerequisites.subprocess.run', side_effect=fake_run):
            with self.assertRaises(ValueError): probe_compiler(self.compiler, self.evidence, False)

    def test_compiler_changed_during_probe_rejected(self):
        def fake_run(argv, **kwargs):
            self.compiler.write_bytes(b'changed')
            return self.process()
        with patch('check_release_prerequisites.subprocess.run', side_effect=fake_run):
            with self.assertRaises(ValueError): probe_compiler(self.compiler, self.evidence, False)

    def test_explicit_compiler_no_fallback(self):
        with patch('check_release_prerequisites.subprocess.run', return_value=self.process(code=2)):
            with self.assertRaises(ValueError): choose_compiler(str(self.compiler), self.evidence)

    def test_input_hash_rejection(self):
        with self.assertRaises(ValueError): require_hash(self.compiler, '0'*64)
        with self.assertRaises(OSError): require_hash(self.root/'missing', '0'*64)
        expected=hashlib.sha256(self.compiler.read_bytes()).hexdigest()
        self.assertEqual(require_hash(self.compiler, expected), expected)

    def test_disk_reserve(self):
        sdk=self.root/'sdk.zip'
        with zipfile.ZipFile(sdk, 'w') as z: z.writestr('test', b'123')
        with patch('check_release_prerequisites.shutil.disk_usage', return_value=shutil._ntuple_diskusage(30*GIB, 19*GIB, 11*GIB)):
            with self.assertRaises(ValueError): check_capacity(sdk, self.root)
        with patch('check_release_prerequisites.shutil.disk_usage', return_value=shutil._ntuple_diskusage(30*GIB, 7*GIB, 23*GIB)):
            self.assertEqual(check_capacity(sdk, self.root)['RequiredBytes'], 12*GIB)

    def test_exact_reference_inventory(self):
        self.assertEqual(len(REFERENCE_HASHES), 8)
        self.assertTrue(all(len(h)==64 for h in REFERENCE_HASHES.values()))


if __name__ == '__main__': unittest.main(verbosity=2)
