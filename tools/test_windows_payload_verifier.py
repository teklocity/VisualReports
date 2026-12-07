#!/usr/bin/env python3
"""Deterministic fail-closed verifier selftests using synthetic/no-executable files."""
import json
import shutil
from pathlib import Path
from tempfile import TemporaryDirectory
from verify_windows_payload import verify, APPS, LEGAL, ROOT


def create_fake(root: Path, publish: Path, installed: Path) -> None:
    for app, name in APPS.items():
        folder = publish / app
        folder.mkdir(parents=True, exist_ok=True)
        for extension in ('.exe', '.dll', '.runtimeconfig.json'):
            (folder / (name + extension)).write_bytes(b'UNEXECUTABLE TEST CONTENT')
        (folder / (name + '.deps.json')).write_text(json.dumps({
            'libraries': {'Avalonia/12.1.2': {'type': 'package'},
                          'VisualReports/1.0.0': {'type': 'project'}}}))
        destination = installed / app
        destination.mkdir(parents=True, exist_ok=True)
        (destination / (name + '.exe')).write_bytes(b'UNEXECUTABLE TEST CONTENT')
    for relative in LEGAL:
        file = installed / relative
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_bytes(b'PLACEHOLDER LEGAL FIXTURE')
    shutil.copytree(root / 'third_party/licenses/vendor', installed / 'Legal/Vendor', dirs_exist_ok=True)
    shutil.copyfile(root / 'third_party/licenses/vendor-inventory.json', installed / 'Legal/vendor-inventory.json')
    shutil.copyfile(root / 'third_party/VENDOR-NOTICE-SUPPLEMENT.md', installed / 'Legal/VENDOR-NOTICE-SUPPLEMENT.md')


def run() -> int:
    passed = 0
    with TemporaryDirectory() as tmp:
        publish, installed = Path(tmp) / 'publish', Path(tmp) / 'installed'
        create_fake(ROOT, publish, installed)
        result = verify(ROOT, publish, installed)
        assert result['status'] == 'PASS_SCOPED_ONLY' and not result['production_approved'], result['errors']
        passed += 1
        original = publish / 'Designer' / 'VisualReports.Designer.Avalonia.deps.json'
        original.write_text(json.dumps({'libraries': {'Unnoticed.Dependency/99.0': {'type': 'package'}}}))
        assert verify(ROOT, publish, installed)['status'] == 'FAIL_BLOCKED'
        passed += 1
        original.write_text('{BROKEN JSON')
        assert verify(ROOT, publish, installed)['status'] == 'FAIL_BLOCKED'
        passed += 1
        original.unlink()
        assert verify(ROOT, publish, installed)['status'] == 'FAIL_BLOCKED'
        passed += 1
        create_fake(ROOT, publish, installed)
        (installed / 'Legal/ANGLE-LICENSE.txt').unlink()
        assert verify(ROOT, publish, installed)['status'] == 'FAIL_BLOCKED'
        passed += 1
        (installed / 'Legal/ANGLE-LICENSE.txt').write_bytes(b'FIXTURE')
        (installed / 'Designer/VisualReports.Designer.Avalonia.exe').write_bytes(b'TAMPERED')
        assert verify(ROOT, publish, installed)['status'] == 'FAIL_BLOCKED'
        passed += 1
        create_fake(ROOT, publish, installed)
        next((installed / 'Legal/Vendor').glob('*')).write_bytes(b'TAMPERED')
        assert verify(ROOT, publish, installed)['status'] == 'FAIL_BLOCKED'
        passed += 1
        assert verify(ROOT, Path(tmp) / 'not-published')['status'] == 'FAIL_BLOCKED'
        passed += 1
    print(f'Windows payload verifier fail-closed tests: {passed}/{passed} PASS (synthetic fixtures; NOT native publish proof)')
    return passed

if __name__ == '__main__':
    run()
