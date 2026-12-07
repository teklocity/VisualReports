#!/usr/bin/env python3
"""Fail when release-stage labels leak into product code, docs or tooling.

Development/release labels belong to an external packaging folder, not the product itself.
"""
from pathlib import Path
import re
import sys

root = Path(__file__).resolve().parents[1]
dirs = ['src', 'samples', 'tests', 'docs', 'windows', '.github', 'tools']
extensions = {'.cs', '.csproj', '.props', '.ps1', '.md', '.yml', '.yaml', '.json', '.slnx', '.txt', '.py'}
bad = []
# Alpha channels are not product release stages: exclude dotted member access
# (color.Alpha) and slash-delimited technical descriptions (format/alpha).
# Still reject release stage wording such as "Visual Reports Alpha" and "Alpha 2".
forbidden = re.compile(r'(?<![./])\balpha(?:[\W_]*\d+)?\b', re.IGNORECASE)
for base in dirs:
    for f in (root / base).rglob('*'):
        if not f.is_file() or f.suffix not in extensions or set(f.parts) & {'bin', 'obj', '_site'}:
            continue
        if forbidden.search(f.name):
            bad.append(f'{f.relative_to(root)}: filename contains release label')
        if f == Path(__file__).resolve():
            continue  # Do not flag this rule's own signature.
        try:
            value = f.read_text(encoding='utf-8-sig')
        except UnicodeError:
            continue
        for n, line in enumerate(value.splitlines(), 1):
            if forbidden.search(line):
                bad.append(f'{f.relative_to(root)}:{n}: release label found')
for name in ['README.md', 'GETTING-STARTED.md', 'Directory.Build.props']:
    t = root / name
    if t.exists() and forbidden.search(t.read_text(encoding='utf-8')):
        bad.append(f'{name}: release label found')
if bad:
    print('FAIL: release-specific naming found in product files:', *bad, sep='\n', file=sys.stderr)
    raise SystemExit(1)
print('PASS: product identity independent of distribution folder labels')
