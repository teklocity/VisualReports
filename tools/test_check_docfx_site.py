#!/usr/bin/env python3
"""Reject missing guide, namespace, broken links, missing member and broken xref."""
from pathlib import Path
from tempfile import TemporaryDirectory
import subprocess, sys, json
from check_api_coverage import check
root = Path(__file__).resolve().parents[1]
checker = Path(__file__).with_name('check_docfx_site.py')
spec = json.loads((root/'docs/api-coverage-baseline.json').read_text())
with TemporaryDirectory() as temp:
    site=Path(temp)
    def run(): return subprocess.run([sys.executable,str(checker),str(site)],capture_output=True,text=True)
    assert run().returncode != 0
    files=['index.html']+['articles/'+p.stem+'.html' for p in (root/'docs/articles').glob('*.md')]+['assets/'+p.relative_to(root/'docs/assets').as_posix() for p in (root/'docs/assets').rglob('*') if p.is_file()]+['api/'+n+'.html' for n in spec['assemblies']]
    for n in files:
        p=site/n;p.parent.mkdir(parents=True,exist_ok=True);p.write_text('<html>'+'a'*160+'</html>')
    assert run().returncode==0,run().stderr
    p=site/'index.html'; original=p.read_text();p.write_text(original+'<a href="missing.html">bad</a>');assert run().returncode!=0;p.write_text(original)
    p=site/'api/VisualReports.Preview.WinForms.html';p.unlink();assert run().returncode!=0;p.write_text(original)
    p=site/'articles/programming-guide.html';p.unlink();assert run().returncode!=0;p.write_text(original)
    def xrefs(ids,fragment=''):
        (site/'xrefmap.yml').write_text('references:\n'+''.join(f'- uid: {i}\n  href: index.html{fragment}\n  commentId: {i}\n' for i in ids))
    ids=spec['requiredCommentIds'];xrefs(ids);assert not check(site,spec,baseline_only=True)[0]
    xrefs([i for i in ids if 'Preview.WinForms' not in i]);assert check(site,spec,baseline_only=True)[0];assert not check(site,spec,portable=True,baseline_only=True)[0]
    xrefs(ids[:-1]);assert check(site,spec,baseline_only=True)[0]
    xrefs(ids,'#absent');assert check(site,spec,baseline_only=True)[0]
    assert check(site,spec,baseline_only=False)[0], 'Missing current compiled XML must fail'
print('PASS: site and API gates reject missing guides, namespaces, member IDs, xref anchors and compiled XML.')
