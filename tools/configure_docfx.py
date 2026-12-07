#!/usr/bin/env python3
"""Generate explicit partial Linux config. Full config includes all 11 projects."""
import json
from pathlib import Path
root = Path(__file__).resolve().parents[1] / 'docs'
config = json.loads((root / 'docfx.json').read_text(encoding='utf-8'))
source = config['metadata'][0]['src'][0]['files']
win = 'VisualReports.Preview.WinForms/VisualReports.Preview.WinForms.csproj'
assert source.count(win) == 1, 'Full config must contain WinForms'
source.remove(win)
config['build']['output'] = '_site-portable'
config['build']['globalMetadata']['_appFooter'] = 'TEKlocity | Portable documentation only — WinForms API omitted'
(root / 'docfx.portable.generated.json').write_text(json.dumps(config, indent=2)+'\n',encoding='utf-8')
print('Generated portable-only config. Clean docs/api before running; never ship portable site as full reference.')
