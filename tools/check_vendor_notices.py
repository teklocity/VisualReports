#!/usr/bin/env python3
"""Verify exact supplied vendor notice bytes and optional installed legal payload."""
import argparse,csv,hashlib,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]

def check(root,installed=None):
    errors=[]; inventory=root/'third_party/licenses/vendor-inventory.json'; raw=inventory.read_bytes(); spec=json.loads(raw); expected={}
    with (root/'engineering/OSS-PACKAGE-METADATA-20261117.csv').open(newline='',encoding='utf-8-sig') as f:expected={(r['package_id'],r['version']):r['local_nupkg_sha256'] for r in csv.DictReader(f)}
    actual={}; paths=set(); occurrences=0
    for package in spec['packages']:
        key=(package['package'],package['version'])
        if key in actual:errors.append(f'Duplicate package {key}')
        actual[key]=package['packageSha256']
        for d in package['documents']:
            occurrences+=1; f=root/d['repositoryPath']; paths.add(f.resolve())
            if not f.resolve().is_relative_to((root/'third_party/licenses/vendor').resolve()) or not f.is_file() or f.stat().st_size!=d['bytes'] or hashlib.sha256(f.read_bytes()).hexdigest()!=d['sha256']:
                errors.append(f'Missing/changed vendor document: {d["repositoryPath"]}')
            if installed:
                v=installed/'Legal/Vendor'/f.name
                if not v.is_file() or hashlib.sha256(v.read_bytes()).hexdigest()!=d['sha256']:errors.append(f'Installed vendor document missing/changed: {v.name}')
    if actual!=expected:errors.append('Package notice inventory differs from recorded supplied hashes')
    if paths!={p.resolve() for p in (root/'third_party/licenses/vendor').glob('*') if p.is_file()}:errors.append('Vendor notice file inventory mismatch')
    recipe=(root/'installer/VisualReports.iss').read_text()
    for entry in [r'Source: "..\third_party\licenses\vendor\*"; DestDir: "{app}\Legal\Vendor"',r'Source: "..\third_party\licenses\vendor-inventory.json"; DestDir: "{app}\Legal"']:
        if entry not in recipe:errors.append('Installer supplemental notice mapping missing: '+entry)
    supplement=root/'third_party/VENDOR-NOTICE-SUPPLEMENT.md'
    if not supplement.is_file():errors.append('Supplemental notice explanation missing')
    if r'Source: "..\third_party\VENDOR-NOTICE-SUPPLEMENT.md"; DestDir: "{app}\Legal"' not in recipe:errors.append('Supplemental notice explanation missing from recipe')
    if installed:
        v=installed/'Legal/VENDOR-NOTICE-SUPPLEMENT.md'
        if not v.is_file() or not supplement.is_file() or v.read_bytes()!=supplement.read_bytes():errors.append('Installed vendor supplement missing/changed')
        inv=installed/'Legal/vendor-inventory.json'
        if not inv.is_file() or inv.read_bytes()!=raw:errors.append('Installed vendor inventory missing/changed')
    return errors,len(actual),occurrences,len(paths)
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--installed-root',type=Path);a=p.parse_args();errors,n,o,f=check(ROOT,a.installed_root)
    for e in errors:print('FAIL:',e)
    print(f'{"FAIL" if errors else "PASS"}: {n} packages, {o} original notice occurrences, {f} unique notice files; source/recorded bytes only, not legal clearance.')
    raise SystemExit(bool(errors))
