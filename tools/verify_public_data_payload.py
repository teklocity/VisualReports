#!/usr/bin/env python3
"""Verify exact public-data snapshot and attribution in a real build/publish/install tree."""
import argparse
import hashlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
NAMES = ('ATTRIBUTION.md', 'provenance.json', 'raw/sec-microsoft-companyfacts.json',
         'raw/treasury-average-interest-rates.json', 'raw/worldbank-us-gdp.json')

def check(root, target):
    source = root / 'samples/data/real-world'
    expected = set(NAMES)
    folder = target / 'real-world'
    actual = {p.relative_to(folder).as_posix() for p in folder.rglob('*') if p.is_file()}
    errors = [f'missing {n}' for n in sorted(expected - actual)] + [f'unexpected {n}' for n in sorted(actual - expected)]
    for n in NAMES:
        original = source / n if n == 'ATTRIBUTION.md' else source / 'snapshot' / n
        copy = folder / n
        if not original.is_file():
            errors.append(f'missing source {n}')
        elif copy.is_file() and hashlib.sha256(original.read_bytes()).digest() != hashlib.sha256(copy.read_bytes()).digest():
            errors.append(f'hash mismatch {n}')
    return errors

if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('target', type=Path, help='app folder containing real-world/')
    args = parser.parse_args()
    issues = check(ROOT, args.target)
    for issue in issues: print('FAIL:', issue)
    print('FAIL public-data payload' if issues else 'PASS exact 5 public-data/attribution files (not legal clearance)')
    raise SystemExit(bool(issues))
