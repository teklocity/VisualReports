#!/usr/bin/env python3
"""Negative tests for stable SDK graph promotion; no package downloads."""
import copy,json
from pathlib import Path
from qualify_sdk_ci import compare_locks
root=Path(__file__).resolve().parents[1]
s=root/'samples/NuGetSdkHeadlessStable'; historical=json.loads((s/'packages.preview2-baseline.json').read_text()); stable=json.loads((s/'packages.lock.json').read_text()); compare_locks(historical,stable)
print('PASS real NuGet-generated stable lock agrees with reviewed historical graph')
for kind in ['third-party hash','third-party version','first-party requested','first-party edge']:
    broken=copy.deepcopy(stable); graph=broken['dependencies']['net10.0']
    if kind=='third-party hash':graph['SkiaSharp']['contentHash']='wrong'
    if kind=='third-party version':graph['SkiaSharp']['resolved']='3.119.5'
    if kind=='first-party requested':graph['TEKlocity.VisualReports.Engine']['requested']='[1.0.0, )'
    if kind=='first-party edge':graph['TEKlocity.VisualReports.Engine']['dependencies']['TEKlocity.VisualReports.Core']='1.1.0-preview.2'
    try:compare_locks(historical,broken)
    except (AssertionError,ValueError):print('PASS rejected '+kind)
    else:raise SystemExit('FAIL accepted '+kind)
