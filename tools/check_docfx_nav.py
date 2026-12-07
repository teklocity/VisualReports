#!/usr/bin/env python3
"""Validate DocFX modern's two-level navbar contract and article sidebar coverage."""
import json, sys
from pathlib import Path
from urllib.parse import urlsplit
ROOT=Path(__file__).resolve().parents[1]
EXPECTED = {'Start here': 'articles/programming-guide.html', 'Design reports': 'articles/designer-manual.html', 'Reporting and output': 'articles/execution-model.html', 'Application integration': 'articles/private-nuget-sdk.html', 'Samples': 'articles/sample-gallery.html', 'Architecture and maintenance': 'articles/architecture-decisions.html'}

def verify(site):
    site=Path(site).resolve()
    nav=json.loads((site/'toc.json').read_text(encoding='utf-8-sig'))['items']
    def target(node, base):
        href=node.get('href')
        assert isinstance(href,str) and href, f"Missing navbar destination: {node.get('name')}"
        url=urlsplit(href)
        assert not url.scheme and not url.netloc and not url.query and not url.fragment and not href.startswith('/'), href
        path=(base/url.path).resolve()
        assert path.is_relative_to(site) and path.is_file(), f"Missing destination: {href}"
        return path
    guides=[x for x in nav if x['name']=='Product guides']
    assert len(guides)==1
    assert {x['name']:x.get('href') for x in guides[0]['items']}==EXPECTED, 'Product guides must have explicit navigable destinations'
    for node in nav:
        for child in node.get('items',[node]):
            target(child,site)
    def walk(nodes,base):
        for node in nodes:
            if node.get('href'): yield target(node,base)
            yield from walk(node.get('items',[]),base)
    sidebar=set(walk(json.loads((site/'articles/toc.json').read_text(encoding='utf-8-sig'))['items'],site/'articles'))
    root_sidebar=set(walk(guides[0]['items'],site))
    articles={site/'articles'/f.with_suffix('.html').name for f in (ROOT/'docs/articles').glob('*.md')}
    assert articles<=sidebar, f'Missing article sidebar entries: {articles-sidebar}'
    assert articles<=root_sidebar, f'Missing root sidebar entries: {articles-root_sidebar}'
    home=(site/'index.html').read_text(encoding='utf-8-sig')
    assert 'private Release Candidate' not in home
    assert (site/'articles/release-status.html').is_file()
    print(f'PASS: {len(EXPECTED)} guide dropdown targets, {len(articles)} article sidebar pages, version-only homepage label')

if __name__=='__main__': verify(sys.argv[1])
