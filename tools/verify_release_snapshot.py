"""Verify a committed Git archive against its complete tree before isolated extraction."""
import csv
import hashlib
import subprocess
import sys
import zipfile
from pathlib import Path, PurePosixPath


def verify(repo, commit, archive, destination, manifest):
    raw = subprocess.check_output(['git', '-C', str(repo), 'ls-tree', '-rz', commit])
    expected = {}
    for record in raw.split(b'\0'):
        if not record:
            continue
        meta, name = record.split(b'\t', 1)
        mode, kind, blob = meta.decode('ascii').split()
        name = name.decode('utf-8')
        if mode not in ('100644', '100755') or kind != 'blob':
            raise ValueError(f'Unsupported source tree entry: {name} {mode}')
        expected['VisualReports/' + name] = blob
    if not expected:
        raise ValueError('Empty source tree')
    if (destination / 'VisualReports').exists():
        raise ValueError('Snapshot destination already exists')
    rows = []
    with zipfile.ZipFile(archive) as z:
        files = {}
        seen = set()
        for member in z.infolist():
            name = member.filename.rstrip('/')
            parts = name.split('/')
            if (not name or parts[0] != 'VisualReports' or any(
                not x or x in ('.', '..') or x.endswith((' ', '.')) or ':' in x or '\\' in x
                for x in parts
            )):
                raise ValueError(f'Unsafe archive path: {name}')
            if name.casefold() in seen:
                raise ValueError(f'Duplicate/case-colliding archive path: {name}')
            seen.add(name.casefold())
            mode = (member.external_attr >> 16) & 0o170000
            if mode not in (0, 0o040000, 0o100000):
                raise ValueError(f'Unsupported archive entry: {name}')
            if not member.is_dir():
                files[name] = member
        if set(files) != set(expected):
            raise ValueError('Archive inventory differs from committed Git tree')
        # Check every blob before writing anything; CRC is checked by ZipFile.read.
        for name in sorted(files):
            data = z.read(files[name])
            blob = hashlib.sha1(f'blob {len(data)}\0'.encode('ascii') + data).hexdigest()
            if blob != expected[name]:
                raise ValueError(f'Git blob mismatch: {name}')
            rows.append((name, hashlib.sha256(data).hexdigest(), blob))
        for name in sorted(files):
            target = destination.joinpath(*PurePosixPath(name).parts)
            target.parent.mkdir(parents=True, exist_ok=True)
            with target.open('xb') as f:
                f.write(z.read(files[name]))
    with manifest.open('x', encoding='utf-8', newline='') as f:
        w = csv.writer(f)
        w.writerow(['File', 'SHA256', 'GitBlob'])
        w.writerows(rows)
    print(f'PASS: {len(rows)} committed files match Git blobs and exact archive inventory')


if __name__ == '__main__':
    repo, commit, archive, destination, manifest = sys.argv[1:]
    verify(Path(repo), commit, Path(archive), Path(destination), Path(manifest))
