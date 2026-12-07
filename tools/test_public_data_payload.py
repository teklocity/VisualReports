from pathlib import Path
from tempfile import TemporaryDirectory
from shutil import copy2
from verify_public_data_payload import ROOT, NAMES, check

with TemporaryDirectory() as tmp:
    target = Path(tmp)
    source = ROOT / 'samples/data/real-world'
    for n in NAMES:
        dst = target / 'real-world' / n
        dst.parent.mkdir(parents=True, exist_ok=True)
        copy2(source / n if n == 'ATTRIBUTION.md' else source / 'snapshot' / n, dst)
    assert not check(ROOT, target)
    (target / 'real-world/ATTRIBUTION.md').unlink()
    assert 'missing ATTRIBUTION.md' in check(ROOT, target)
    copy2(source / 'ATTRIBUTION.md', target / 'real-world/ATTRIBUTION.md')
    (target / 'real-world/provenance.json').write_text('{}')
    assert 'hash mismatch provenance.json' in check(ROOT, target)
    copy2(source / 'snapshot/provenance.json', target / 'real-world/provenance.json')
    (target / 'real-world/extra.json').write_text('{}')
    assert 'unexpected extra.json' in check(ROOT, target)
    (target / 'real-world/extra.json').unlink()
    (target / 'real-world/raw/sec-microsoft-companyfacts.json').unlink()
    assert 'missing raw/sec-microsoft-companyfacts.json' in check(ROOT, target)
    print('5/5 PASS public-data payload positive and negative cases')
