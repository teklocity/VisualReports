#!/usr/bin/env python3
"""Fail-closed source-asset provenance gate for Visual Reports release-review fork.

Only approved, locally-generated artwork can appear in the embedded sample set.
This is an IMAGE provenance gate, not a copyright opinion or general security audit.
"""
import hashlib
import json
import sys
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / 'src/VisualReports.Samples/Assets'
KNOWN = {
    'demo-badge.jpg':'c69a4be3ae636bf2a33ead4b2ff3c0efce90f832343b193263fa7479ca6bd807',
    'demo-portrait.png':'40535067fbc8c1e7d95c9b0e73a8907b7996f01bab431265f15e8912633111aa',
    'northwind-employee-01.png':'8e75969a5765c2f9a735cf064d3ee86d0567b23ed10edb69d09f16069b39ae2d',
    'northwind-employee-02.png':'d0e463eadda215331919d0ac84479587173ab2c6ab75f22a1e4c2cd2c9fa2acb',
    'northwind-employee-03.png':'7ffcd266c4e9667d9f80489e2507626b94c7e24902e88c2d03d612cf1ec26b8f',
    'northwind-employee-04.png':'a8f2510d3332e20337057eb4eddcb441fd1926c241fcd340599a68bfc0e1e620',
    'northwind-employee-05.png':'fd3f0927d58542c3d031d3f3836dac6ea0a6980828c9a22c417fd03fbe6811c0',
    'northwind-employee-06.png':'d2b397f66daba15585aa2f575c5461578402f1f24d575f1f40040f3a3e571f4c',
    'northwind-employee-07.png':'3a5c97c1566c348f1359a4b2cb477fb0d1afaa14e98ee05918cd2d0f8cc6fa46',
    'northwind-employee-08.png':'a868d1489b619985a74c0c28377fca3fd34915f8a52a36b110558e0fc9765989',
    'northwind-employee-09.png':'3bafd81beeb19e1cba189f0f0865793a8c8c85d21bf8441f74be9133ffa62ae0',
}
# Original source asset hashes from the Nov 17 private-RC provenance register.
BANNED = {
    'b1dbab8711269a0cee2d2a45bb8f36df4b05bf22037fb097867a8b7ea3872555',
    'e8a509a3107be2ba0ad563e76ac52497916e556b88a9387e7f073d3d4bcd55a7',
    'e7a4a6a7aece19ad5dafc57f1c702cdf8489b41eb41d11dcb4d34a18a06464bf',
    '6bbcb8187cf18142f81959a28b48205bd0eec85bee0ebb95f462958ae1078010',
    '43180228501599fe9536101867c09f7f81a64f67097ceee5d13861002938d267',
    '9d8331864053efb2a444173cd895e5334271657ca5514a162714c0f516917f35',
    '5cb870ca4c7d442372731c560ff03f9e17fa3cba1661698fbe624f079dc8099b',
    '2cf2dae07d1217df0ae9e18bb944a9ddfa994459bacf7d68172ab6094764e986',
    '613a5903ddc025815fdfabd37009a263f336b1d6c31b8e305c9b9b5e912cf157',
    'e6d7b133fac9f5fe9635bc162a79198d9676abea494f9608f6bcf048f4e4bb3a',
    '4fb1fa61f4a7face54ec4dd59f9a4ede115401f23ee3050987a284dad42a3702',
}
files = sorted([p for p in ASSETS.iterdir() if p.is_file()])
issues = []
if {p.name for p in files} != set(KNOWN):
    issues.append(f'Unexpected/missing embedded assets: {[p.name for p in files]}')
for p in files:
    digest=hashlib.sha256(p.read_bytes()).hexdigest()
    if digest in BANNED: issues.append(f'Historical asset remains: {p}')
    if KNOWN.get(p.name)!=digest: issues.append(f'Unapproved image bytes: {p}')
# Fail if historical photo bytes are copied elsewhere in source tree. Skip generated build
# output, which can contain binary embedded resources and is inspected at installer staging.
for path in ROOT.rglob('*'):
    if not path.is_file() or path.is_symlink(): continue
    if any(part in ('bin','obj','artifacts','.git') for part in path.relative_to(ROOT).parts): continue
    if path.suffix.lower() not in ('.jpg','.jpeg','.png','.bmp','.gif','.webp'): continue
    if hashlib.sha256(path.read_bytes()).hexdigest() in BANNED:
        issues.append(f'Historical image present elsewhere in source: {path.relative_to(ROOT)}')
print(json.dumps({'gate':'release-sample-assets','status':'FAIL' if issues else 'PASS',
                  'expected_first_party_images': len(KNOWN), 'issues':issues},indent=2))
sys.exit(1 if issues else 0)
