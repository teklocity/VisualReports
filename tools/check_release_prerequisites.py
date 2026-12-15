"""Private Windows release toolchain probe. No source writes, downloads, restore or setup output."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile

SDK_SHA512 = '0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282'
REFERENCE_HASHES = {
    'Hosted/VisualReports.Designer.Avalonia-net10.0-win-x64.cdx.json': '8f4779fd3d38bed5563455bb7f34cebc88ad7c3aad511f198627a547a7169bd5',
    'Hosted/VisualReports.Designer.Avalonia-net10.0.cdx.json': '531ac38ebaddf4ace73bddfa5a66c977d9eba056d3f0717ad8a484f1f6facf44',
    'Hosted/VisualReports.Example.PrintPreview-net10.0-win-x64.cdx.json': '5bd95ffc4d73a628ba15d404178d70d4f4322921d2f1583f419a7480964037c9',
    'Hosted/VisualReports.Example.PrintPreview-net10.0.cdx.json': '80ed581a295df41b3fbd2f2864faefe8f8ee09143e74b2e8513a0fcc425b9997',
    'Hosted/windows-payload-preflight.json': '137a8c4b262b4a1684ddf35737f034c04383437599eb369d46d1aa1aea4f2c43',
    'Supplier-SDK-Legal/LICENSE.txt': '7f6839a61ce892b79c6549e2dc5a81fdbd240a0b260f8881216b45b7fda8b45d',
    'Supplier-SDK-Legal/ThirdPartyNotices.txt': '387f2a4d457d0885d65589c117dab1bb9f36f2b8e0dfdcf807855078b05f5450',
    'Expected-Packages.csv': '1e7a625e13e4200d3402d933a46c0118fec5eb8ff090e9d7cc4bdb070efad56c',
}
HISTORICAL_SHA256 = '96d4c568f94fda7be2a3e6049fd4790f174c634e2d31c741ef1af915551bd182'
GIB = 1024**3
# Use the existing compiler's actual engine banner, not PE resource metadata.
ENGINE = re.compile(r'^\s*Compiler engine version:\s*(?:Inno Setup\s+)?(\d+\.\d+\.\d+)(?:\b[^\r\n]*)\r?$', re.M | re.I)
PROBE = '''[Setup]
AppName=Visual Reports compiler probe
AppVersion=1.0
DefaultDirName={localappdata}\\VR-Compiler-Probe
Output=no
Uninstallable=no
SignedUninstaller=no
'''


def digest(path, algorithm='sha256'):
    with Path(path).open('rb') as f:
        return hashlib.file_digest(f, algorithm).hexdigest()


def require_hash(path, expected, algorithm='sha256'):
    actual = digest(path, algorithm)
    if actual.lower() != expected.lower():
        raise ValueError(f'{algorithm} mismatch: {path}')
    return actual


def engine_version(text):
    versions = set(ENGINE.findall(text))
    if len(versions) != 1:
        raise ValueError('Missing or ambiguous compiler engine version in no-output compiler log')
    return versions.pop()


def supported(version, explicit):
    major, minor, patch = map(int, version.split('.'))
    return ((major == 6 and minor >= 3) or major == 7) if explicit else (major, minor, patch) == (6, 7, 3)


def probe_compiler(path, evidence, explicit):
    path = Path(path).resolve(strict=True)
    if path.name.lower() != 'iscc.exe' or not path.is_file():
        raise ValueError(f'Not an ISCC executable: {path}')
    before = digest(path)
    with tempfile.TemporaryDirectory(prefix='inno-probe-', dir=evidence) as temp:
        script = Path(temp) / 'probe.iss'
        script.write_text(PROBE, encoding='ascii')
        # Both installed versions advertise /O-; Output=no is also in the script.
        result = subprocess.run([str(path), '/O-', str(script)], cwd=temp,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                timeout=60, check=False)
        text = result.stdout.decode('utf-8', errors='replace')
        (evidence / 'compiler-probe.log').write_bytes(result.stdout)
        (evidence / 'compiler-probe.exit.txt').write_text(str(result.returncode), encoding='ascii')
        if result.returncode != 0:
            raise ValueError(f'Inno no-output probe failed ({result.returncode}); see compiler-probe.log')
        if any(p.is_file() for p in Path(temp).rglob('*.exe')):
            raise ValueError('Unexpected executable output from no-output probe')
        version = engine_version(text)
        if not supported(version, explicit):
            raise ValueError(f'Inno {version} violates compiler selection policy (explicit={explicit})')
    require_hash(path, before)
    return {'Path': str(path), 'Version': version, 'SHA256': before,
            'ExplicitSelection': explicit, 'HistoricalVersion': '6.7.3'}


def compiler_candidates(explicit):
    if explicit:
        yield Path(explicit)
        return
    roots = [Path(os.environ['LOCALAPPDATA']) / 'Programs'] if os.environ.get('LOCALAPPDATA') else []
    roots.extend(Path(os.environ[k]) for k in ('ProgramFiles', 'ProgramFiles(x86)', 'ProgramW6432') if os.environ.get(k))
    candidates = [root / 'Inno Setup 6' / 'ISCC.exe' for root in roots]
    found = shutil.which('ISCC.exe')
    if found:
        candidates.append(Path(found))
    seen = set()
    for candidate in candidates:
        key = str(candidate).lower()
        if key not in seen and candidate.is_file():
            seen.add(key)
            yield candidate


def choose_compiler(explicit, evidence):
    failures = []
    for index, path in enumerate(compiler_candidates(explicit), 1):
        out = evidence / f'compiler-candidate-{index}'
        out.mkdir()
        try:
            return probe_compiler(path, out, bool(explicit))
        except (OSError, ValueError, subprocess.SubprocessError) as error:
            failures.append(f'{path}: {error}')
            (out / 'failure.txt').write_text(str(error), encoding='utf-8')
    raise ValueError('No acceptable Inno compiler. Default requires 6.7.3; explicitly select another supported compiler with -ISCC. ' + '; '.join(failures))


def check_capacity(sdk, workroot):
    with zipfile.ZipFile(sdk) as archive:
        uncompressed = sum(i.file_size for i in archive.infolist())
    # Conservative engineering reserve, not a guarantee of eventual build capacity.
    required = max(12 * GIB, uncompressed + 10 * GIB)
    available = shutil.disk_usage(workroot).free
    if available < required:
        raise ValueError(f'Insufficient free space on build volume: {available} bytes; require {required}')
    return {'AvailableBytes': available, 'RequiredBytes': required, 'SdkUncompressedBytes': uncompressed}


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--sdk', type=Path, required=True)
    p.add_argument('--references', type=Path, required=True)
    p.add_argument('--workroot', type=Path, required=True)
    p.add_argument('--evidence', type=Path, required=True)
    p.add_argument('--iscc', default='')
    p.add_argument('--historical', type=Path, required=True)
    args = p.parse_args()
    args.evidence.mkdir(parents=True, exist_ok=True)
    result = {'Status': 'BLOCKED_OR_FAIL'}
    try:
        if os.name != 'nt' or sys.version_info < (3, 11):
            raise ValueError('Native Windows and Python 3.11+ required')
        result['Python'] = {'Path': sys.executable, 'Version': sys.version.split()[0], 'SHA256': digest(sys.executable)}
        # A validated runtime is supplied by the PowerShell discovery helper.
        import csv, pathlib, base64, urllib.parse  # noqa: F401
        git = shutil.which('git.exe')
        if not git:
            raise ValueError('Git executable not found')
        g = subprocess.run([git, '--version'], capture_output=True, text=True, timeout=20, check=True)
        result['Git'] = {'Path': git, 'Version': g.stdout.strip()}
        result['SDK'] = {'Path': str(args.sdk), 'SHA512': require_hash(args.sdk, SDK_SHA512, 'sha512')}
        result['ReferenceHashes'] = {r: require_hash(args.references / r, h) for r, h in REFERENCE_HASHES.items()}
        result['Disk'] = check_capacity(args.sdk, args.workroot)
        with tempfile.TemporaryDirectory(prefix='VR-write-probe-', dir=args.workroot) as folder:
            (Path(folder) / 'write-test.txt').write_text('PASS', encoding='ascii')
        if args.historical.is_file():
            result['HistoricalInstaller'] = require_hash(args.historical, HISTORICAL_SHA256)
        else:
            result['HistoricalInstaller'] = 'Not accessible at recorded path; untouched'
        result['Compiler'] = choose_compiler(args.iscc, args.evidence)
        result['Status'] = 'LOCAL_PREREQUISITES_PASS'
    except (OSError, ValueError, subprocess.SubprocessError, zipfile.BadZipFile) as error:
        result['Failure'] = str(error)
    (args.evidence / 'local-prerequisites.json').write_text(json.dumps(result, indent=2), encoding='utf-8')
    print(json.dumps(result, indent=2))
    return 0 if result['Status'] == 'LOCAL_PREREQUISITES_PASS' else 1


if __name__ == '__main__':
    raise SystemExit(main())
