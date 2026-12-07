#!/usr/bin/env python3
"""Read-only, fail-closed Visual Reports Windows payload and dependency-notice check.

This verifies *staged binary trees*, not provenance rights, current advisories,
install/uninstall, signatures, accessibility or owner release authorization.
"""
from __future__ import annotations
import argparse
import csv
import hashlib
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
APPS = {
    'Designer': 'VisualReports.Designer.Avalonia',
    'Dashboard': 'VisualReports.Example.PrintPreview',
}
LEGAL = (
    'LICENSE', 'NOTICE',
    'Legal/THIRD-PARTY-NOTICES.md', 'Legal/ANGLE-LICENSE.txt',
    'Legal/MIT-LICENSE.txt', 'Legal/NORTHWIND-NOTICE.md',
    'Legal/NORTHWIND-LEGACY-PORTRAITS-NOTICE.md',
    'Legal/OSS-NUGET-DEPENDENCY-INVENTORY-20261110.csv',
)


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b''):
            h.update(block)
    return h.hexdigest()


def verify(root: Path, publish_root: Path, installed_root: Path | None = None) -> dict:
    errors: list[str] = []
    warnings: list[str] = []
    apps: dict[str, dict] = {}
    declared: dict[str, str] = {}
    csv_path = root / 'engineering/OSS-PACKAGE-METADATA-20261117.csv'
    if csv_path.is_file():
        try:
            with csv_path.open(encoding='utf-8-sig', newline='') as file:
                for row in csv.DictReader(file):
                    name, ver = row['package_id'], row['version']
                    if name.lower() in declared and declared[name.lower()] != ver:
                        errors.append(f'Conflicting notice versions for {name}')
                    declared[name.lower()] = ver
        except (OSError, KeyError, UnicodeError) as exc:
            errors.append(f'Invalid notice inventory: {exc}')
    else:
        errors.append('Missing source package notice inventory')
    notice = root / 'third_party/THIRD-PARTY-NOTICES.md'
    if not notice.is_file() or not notice.read_bytes():
        errors.append('Missing third-party notices')

    seen_packages: dict[str, str] = {}
    for app, name in APPS.items():
        folder = publish_root / app
        entry = {'files': {}, 'packages': {}, 'status': 'FAIL'}
        apps[app] = entry
        if not folder.is_dir():
            errors.append(f'Missing actual {app} publish tree: {folder}')
            continue
        for ext in ('.exe', '.dll', '.deps.json', '.runtimeconfig.json'):
            binary = folder / (name + ext)
            if not binary.is_file() or binary.stat().st_size == 0:
                errors.append(f'{app} missing {binary.name} (not an actual publish output)')
            else:
                entry['files'][binary.name] = {'size': binary.stat().st_size, 'sha256': sha256(binary)}
        depfile = folder / (name + '.deps.json')
        if depfile.is_file():
            try:
                graph = json.loads(depfile.read_text(encoding='utf-8'))
                libs = graph['libraries']
                if not isinstance(libs, dict) or not libs:
                    raise ValueError('libraries is missing or empty')
                for key, value in libs.items():
                    if value.get('type') != 'package':
                        continue
                    if '/' not in key:
                        errors.append(f'{app} invalid package graph key {key}')
                        continue
                    package, version = key.rsplit('/', 1)
                    entry['packages'][package] = version
                    if declared.get(package.lower()) != version:
                        errors.append(f'{app} published package has no matching declared notice: {package} {version}')
                    if package.lower() in seen_packages and seen_packages[package.lower()] != version:
                        errors.append(f'Apps resolve different package versions for {package}')
                    seen_packages[package.lower()] = version
            except (ValueError, KeyError, TypeError, UnicodeError, OSError) as exc:
                errors.append(f'{app} invalid dependency graph: {exc}')
        # A downloaded full Northwind dataset is private local operator material;
        # neither app should accidentally publish it as a standalone file.
        for unsafe in ('northwind.json', 'appearance.json', 'user-secrets.json'):
            if list(folder.rglob(unsafe)):
                errors.append(f'{app} publish tree contains operator/private material: {unsafe}')
        if not entry['packages']:
            errors.append(f'{app} dependency graph has no NuGet packages: cannot reconcile notice closure')
        if not any(x.startswith(f'{app} ') or f'{app} publish' in x for x in errors):
            entry['status'] = 'SOURCE_PAYLOAD_PREFLIGHT_PASS'

    if installed_root is not None:
        for relative in LEGAL:
            file = installed_root / relative
            if not file.is_file() or not file.stat().st_size:
                errors.append(f'Installed payload missing required attribution: {relative}')
        for app, name in APPS.items():
            file = installed_root / app / (name + '.exe')
            if not file.is_file() or not file.stat().st_size:
                errors.append(f'Installed payload missing {app} entrypoint')
            elif name + '.exe' in apps[app]['files'] and sha256(file) != apps[app]['files'][name + '.exe']['sha256']:
                errors.append(f'Installed {app} executable differs from tested publish tree')
        from check_vendor_notices import check as check_vendor
        try:
            errors.extend(check_vendor(root, installed_root)[0])
        except (OSError, ValueError, KeyError) as e:
            errors.append(f"Installed vendor notice inventory invalid: {e}")
        warnings.append('Installed-file presence/hash checks are not an MSI/Inno installer lifecycle or uninstallation test.')
    else:
        warnings.append('Installed Legal/ and installer lifecycle NOT checked: pass --installed-root after native installation.')
    warnings.extend([
        'Offline source/payload inspection is NOT a live NuGet vulnerability or native-component security audit.',
        'NuGet declared-license metadata is NOT trademark, embedded-native-asset or legal clearance.',
        'No code signing/publisher trust, Narrator, Windows contrast themes or owner authorization is established.',
    ])
    return {
        'gate': 'Visual Reports private Windows binary notice closure',
        'status': 'PASS_SCOPED_ONLY' if not errors else 'FAIL_BLOCKED',
        'production_approved': False,
        'parent_source_authorized_for_publication': False,
        'publish_root': str(publish_root),
        'installed_root': str(installed_root) if installed_root else None,
        'apps': apps,
        'identified_packages': seen_packages,
        'errors': errors,
        'limitations': warnings,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--publish-root', type=Path, default=ROOT / 'artifacts/installer/publish')
    parser.add_argument('--installed-root', type=Path)
    parser.add_argument('--output', type=Path, default=ROOT / 'artifacts/qa/windows-payload-preflight.json')
    args = parser.parse_args()
    result = verify(ROOT, args.publish_root, args.installed_root)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, indent=2, sort_keys=True) + '\n', encoding='utf-8')
    print('Windows published-payload preflight:', result['status'])
    for failure in result['errors']:
        print('FAIL:', failure)
    print('Evidence:', args.output)
    return 1 if result['errors'] else 0


if __name__ == '__main__':
    sys.exit(main())
