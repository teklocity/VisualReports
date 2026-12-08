#!/usr/bin/env python3
"""SDK graph promotion and disposable workspace lifecycle guards; no package downloads."""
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

# Simulated Windows cleanup failures; hosted Windows remains the real gate.
import os
from unittest.mock import Mock, patch
import qualify_sdk_ci as sdk

def lock_error(code=5):
    exc=PermissionError('simulated cleanup lock')
    exc.winerror=code
    return exc

def check_cleanup(effects, windows=True, body_error=None, expected=None, retries=0):
    workspace=Mock(); workspace.name='simulated-workspace'
    workspace.cleanup.side_effect=effects
    with patch.object(sdk.tempfile,'TemporaryDirectory',return_value=workspace), patch.object(sdk,'WIN',windows), patch.object(sdk.time,'sleep') as sleep:
        try:
            with sdk.isolated_workspace() as path:
                assert path==Path(workspace.name)
                if body_error:raise body_error
        except Exception as exc:
            if expected is None or not isinstance(exc,expected):raise
        else:
            assert expected is None, 'Expected failure was suppressed'
        assert workspace.cleanup.call_count==retries+1
        assert sleep.call_count==retries

check_cleanup([lock_error(),lock_error(32),None],retries=2)
print('PASS transient Windows cleanup locks retried')
check_cleanup([lock_error() for _ in range(6)],expected=PermissionError,retries=5)
print('PASS persistent Windows cleanup failure rejected')
check_cleanup([lock_error(87)],expected=PermissionError)
check_cleanup([lock_error()],windows=False,expected=PermissionError)
print('PASS unrelated and non-Windows cleanup failures rejected')
check_cleanup([None],body_error=ValueError('consumer failed'),expected=ValueError)
print('PASS qualification failure preserved after cleanup')
with sdk.isolated_workspace() as actual:
    (actual/'test.txt').write_text('temporary')
assert not actual.exists()
print('PASS actual disposable workspace removed')
original=os.environ.copy(); env=sdk.isolated_build_env()
assert os.environ==original
assert env['AVALONIA_TELEMETRY_OPTOUT']=='1' and env['MSBUILDDISABLENODEREUSE']=='1'
assert env['DOTNET_CLI_USE_MSBUILD_SERVER']=='0' and env['UseSharedCompilation']=='false'
print('PASS build process controls scoped to child environment')
