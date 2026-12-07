#!/usr/bin/env python3
"""Fail-closed source-only installer/license/identity preflight. NOT release clearance."""
from __future__ import annotations
import csv
from pathlib import Path
import re
import sys
ROOT = Path(__file__).resolve().parents[1]


def check(root: Path = ROOT) -> list[str]:
    errors: list[str] = []
    def require_file(path: str) -> str:
        file = root / path
        if not file.is_file() or not file.read_bytes():
            errors.append('Missing or empty: ' + path)
            return ''
        return file.read_text(encoding='utf-8-sig', errors='replace')

    iss = require_file('installer/VisualReports.iss')
    notice = require_file('NOTICE')
    apache = require_file('LICENSE')
    third = require_file('third_party/THIRD-PARTY-NOTICES.md')
    mit = require_file('third_party/licenses/MIT-LICENSE.txt')
    require_file('third_party/licenses/ANGLE-LICENSE.txt')
    require_file('third_party/NORTHWIND-NOTICE.md')
    require_file('third_party/NORTHWIND-LEGACY-PORTRAITS-NOTICE.md')
    csv_file = root / 'engineering/OSS-PACKAGE-METADATA-20261117.csv'
    if not csv_file.exists():
        errors.append('Missing package metadata inventory')
        packages = []
    else:
        with csv_file.open(encoding='utf-8-sig', newline='') as handle:
            packages = list(csv.DictReader(handle))
    # Deliberately inspect the source installer; compiled Inno payload is a
    # separate Windows-only release gate and MUST be checked before shipping.
    for entry in ('AppId=TEKlocity.VisualReports',
                  'Filename: "{app}\\Designer\\VisualReports.Designer.Avalonia.exe"',
                  'Filename: "{app}\\Dashboard\\VisualReports.Example.PrintPreview.exe"',
                  'Source: "..\\LICENSE"', 'Source: "..\\NOTICE"',
                  'Source: "..\\third_party\\licenses\\ANGLE-LICENSE.txt"',
                  'Source: "..\\third_party\\licenses\\MIT-LICENSE.txt"',
                  'Source: "..\\third_party\\THIRD-PARTY-NOTICES.md"',
                  'Source: "..\\engineering\\OSS-NUGET-DEPENDENCY-INVENTORY-20261110.csv"'):
        if entry not in iss:
            errors.append('Installer source does not include required identity/payload: ' + entry)
    # Exact Start Menu discoverability, with a scoped migration for existing users.
    icons = iss.split('[Icons]', 1)[-1].split('[Run]', 1)[0]
    new_shortcut = r'Name: "{userprograms}\TEKlocity\Visual Reports\Visual Reports Sample Dashboard"; Filename: "{app}\Dashboard\VisualReports.Example.PrintPreview.exe"'
    old_shortcut = r'Name: "{userprograms}\TEKlocity\Visual Reports\Sample Dashboard"'
    old_link = r'Type: files; Name: "{userprograms}\TEKlocity\Visual Reports\Sample Dashboard.lnk"'
    if new_shortcut not in icons or old_shortcut in icons or old_link not in iss.split('[InstallDelete]', 1)[-1].split('[Icons]', 1)[0]:
        errors.append('Dashboard shortcut identity or scoped upgrade migration missing')
    if 'PrivilegesRequired=lowest' not in iss:
        errors.append('Installer elevation requirement changed; reapprove update model')
    if 'Apache License' not in apache or 'Version 2.0' not in apache:
        errors.append('TEKlocity Apache-2.0 license text missing')
    if 'Permission is hereby granted' not in mit:
        errors.append('Standard MIT license text missing')
    if 'not authorize distribution' not in notice.lower():
        errors.append('Source NOTICE removed the unapproved redistribution warning')
    if len(packages) != 28:
        errors.append(f'Expected 28 recorded supplied-package metadata rows, got {len(packages)}')
    for package in packages:
        item, version = package['package_id'], package['version']
        if not re.search(r'^\|\s*' + re.escape(item) + r'\s*\|\s*' + re.escape(version) + r'\s*\|', third, re.M):
            errors.append('Package attribution not listed: ' + item + ' ' + version)
    if 'public release' not in third.lower() and 'release is authorized' not in third.lower():
        errors.append('Third-party notice must disclose authorization boundary')
    # Supplemental package-supplied notice bytes and installer mappings.
    from check_vendor_notices import check as check_vendor
    try:
        errors.extend(check_vendor(root)[0])
    except (OSError, ValueError, KeyError) as e:
        errors.append(f"Vendor notice inventory invalid: {e}")
    return errors


if __name__ == '__main__':
    issues = check()
    if issues:
        for issue in issues: print('FAIL:', issue)
        print(f'SOURCE DISTRIBUTION PREFLIGHT: FAIL ({len(issues)} issue(s)); distribution not permitted')
        sys.exit(1)
    print('SOURCE DISTRIBUTION PREFLIGHT: PASS (28 package notices, source installer identity and legal payload references)')
    print('LIMITS: no native Windows installer/payload, live advisory, asset rights, UIA, code signing or production approval checked')
