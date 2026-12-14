"""Packaging-only fixture tests; never represent synthetic payloads as native builds."""
import csv
import json
import shutil
import tempfile
import unittest
import zipfile
from pathlib import Path
from complete_installer_payload import complete, digest, sha


class PayloadTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        root = Path(self.tmp.name)
        self.source, self.evidence, self.refs, self.cache = [root / n for n in ('source', 'evidence', 'refs', 'cache')]
        self.sdk = root / 'sdk.zip'
        for p in (self.source, self.evidence / 'SBOM', self.refs / 'Hosted', self.refs / 'Supplier-SDK-Legal', self.cache):
            p.mkdir(parents=True)
        runtime = {n: n.encode() for n in ('System.Private.CoreLib.dll', 'coreclr.dll', 'hostfxr.dll', 'hostpolicy.dll')}
        self.runtime = runtime
        rows = []
        for component in ('netcore', 'aspnetcore', 'windowsdesktop'):
            id = f'microsoft.{component}.app.runtime.win-x64'
            path = self.cache / id / '10.0.16' / f'{id}.10.0.16.nupkg'
            path.parent.mkdir(parents=True)
            with zipfile.ZipFile(path, 'w') as z:
                z.writestr('LICENSE.TXT', f'{component} synthetic license')
                if component == 'netcore':
                    for n, b in runtime.items():
                        z.writestr(f'runtimes/win-x64/native/{n}', b)
                    z.writestr('THIRD-PARTY-NOTICES.TXT', 'synthetic notice')
                else:
                    z.writestr(f'runtimes/win-x64/native/{component}.dll', b'unused')
            rows.append((id, '10.0.16', sha(path)))
        with (self.refs / 'Expected-Packages.csv').open('w', newline='') as f:
            w = csv.writer(f); w.writerow(['package_id', 'version', 'sha256']); w.writerows(rows)
        with zipfile.ZipFile(self.sdk, 'w') as z:
            for n in ('LICENSE.txt', 'ThirdPartyNotices.txt'):
                b = n.encode(); z.writestr(n, b); (self.refs / 'Supplier-SDK-Legal' / n).write_bytes(b)
            z.writestr('packs/Microsoft.NETCore.App.Host.win-x64/10.0.16/runtimes/win-x64/native/apphost.exe', b'template')
        preflight = {'status': 'PASS_SCOPED_ONLY', 'apps': {}}
        for app, asm in (('Designer', 'VisualReports.Designer.Avalonia'), ('Dashboard', 'VisualReports.Example.PrintPreview')):
            folder = self.source / 'artifacts/installer/publish' / app; folder.mkdir(parents=True)
            for n, b in runtime.items(): (folder / n).write_bytes(b)
            (folder / (asm + '.exe')).write_bytes(b'generated')
            preflight['apps'][app] = {'packages': {}, 'serviced_runtime': {'included_frameworks': [], 'runtime_packs': [], 'runtime_files': {n: {'sha256':digest(b),'size':len(b)} for n,b in runtime.items()}}, 'files': {asm+'.exe': {'sha256': digest(b'generated'), 'size': len(b'generated')}}}
            bom = {'components': [{'purl': 'pkg:nuget/Test@1.0', 'hashes': [{'alg':'SHA-512','content':'fixture'}]}]}
            for d in (self.refs/'Hosted', self.evidence/'SBOM'):
                (d/f'{asm}-net10.0-win-x64.cdx.json').write_text(json.dumps(bom))
            (self.evidence / f'{app}-assets.json').write_text(json.dumps({'libraries': {}}))
        for d in (self.refs/'Hosted', self.evidence):
            (d/'windows-payload-preflight.json').write_text(json.dumps(preflight))
        real = Path(__file__).resolve().parents[1]
        for n in ('LICENSE', 'NOTICE', 'third_party', 'engineering/OSS-NUGET-DEPENDENCY-INVENTORY-20261110.csv'):
            src, dst = real/n, self.source/n
            dst.parent.mkdir(parents=True, exist_ok=True)
            if src.is_dir(): shutil.copytree(src, dst)
            else: shutil.copyfile(src, dst)

    def execute(self):
        complete(self.source, self.evidence, self.refs, self.cache, self.sdk)

    def test_complete(self):
        self.execute()
        for app in ('Designer', 'Dashboard'):
            folder = self.source/'artifacts/installer/publish'/app
            for n,b in self.runtime.items(): self.assertEqual((folder/n).read_bytes(), b)
            record=json.loads((folder/'Runtime-Legal/Runtime-Attribution.json').read_text())
            self.assertEqual(len(record['matchedRuntimeFiles']), 4)
            self.assertEqual(len(record['matchedRuntimePacks']), 1)
            self.assertEqual(len(record['documents']), 4)
            self.assertTrue((self.evidence/f'{app}-payload.csv').is_file())
        self.assertTrue((self.evidence/'legal-payload.csv').is_file())

    def test_runtime_tampered(self):
        (self.source/'artifacts/installer/publish/Designer/coreclr.dll').write_bytes(b'tampered')
        with self.assertRaisesRegex(ValueError, 'preflight fingerprint mismatch'): self.execute()

    def test_supplier_mismatch_despite_matching_preflight(self):
        file=self.source/'artifacts/installer/publish/Designer/coreclr.dll'
        file.write_bytes(b'tampered')
        for d in (self.refs/'Hosted',self.evidence):
            p=d/'windows-payload-preflight.json'; x=json.loads(p.read_text())
            x['apps']['Designer']['serviced_runtime']['runtime_files']['coreclr.dll']={'sha256':sha(file),'size':file.stat().st_size}
            p.write_text(json.dumps(x))
        with self.assertRaisesRegex(ValueError, 'differs from supplier'): self.execute()

    def test_sdk_legal_mismatch(self):
        (self.refs/'Supplier-SDK-Legal/LICENSE.txt').write_bytes(b'wrong')
        with self.assertRaisesRegex(ValueError, 'SDK legal mismatch'): self.execute()

    def test_duplicate_attribution(self):
        (self.source/'artifacts/installer/publish/Designer/Runtime-Legal').mkdir()
        with self.assertRaisesRegex(ValueError, 'pre-existing Runtime-Legal'): self.execute()

    def test_graph_mismatch(self):
        (self.evidence/'SBOM/VisualReports.Designer.Avalonia-net10.0-win-x64.cdx.json').write_text('{"components":[]}')
        with self.assertRaisesRegex(ValueError, 'SBOM package/hash mismatch'): self.execute()

    def test_package_tampered(self):
        package=next(self.cache.rglob('*.nupkg'))
        with package.open('ab') as f: f.write(b'wrong')
        with self.assertRaisesRegex(ValueError, 'Runtime package identity'): self.execute()


if __name__ == '__main__': unittest.main(verbosity=2)
