#!/usr/bin/env python3
"""Finalize a generated DocFX site with a versioned theme and inline fallback.
Preserves DocFX content, navigation, search and API metadata; idempotent. Run after every DocFX build.
"""
import argparse, hashlib, re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CSS = ROOT / 'docs/templates/teklocity/public/main.css'

def apply(site):
    site = Path(site).resolve()
    css = CSS.read_text(encoding='utf-8')
    if '</style' in css.lower(): raise ValueError('Unsafe inline CSS terminator')
    if not (site/'index.html').is_file(): raise ValueError('Missing generated index.html')
    # Normalize the original stylesheet too; unique URL avoids stale generic main.css.
    (site/'public/main.css').write_bytes(CSS.read_bytes())
    name = 'teklocity-brand-' + hashlib.sha256(CSS.read_bytes()).hexdigest()[:16] + '.css'
    (site/'public'/name).write_bytes(CSS.read_bytes())
    count = 0
    for page in sorted(site.rglob('*.html')):
        html = page.read_text(encoding='utf-8-sig')
        if page.name == 'toc.html': continue
        if '<img id="logo"' not in html: raise ValueError(f'Missing DocFX logo: {page}')
        html = re.sub(r'<style id="teklocity-brand-fallback">.*?</style>\n  ', '', html, flags=re.S)
        html, n = re.subn(r'(<link rel="stylesheet" href="(?:\.\./)*public/)(?:main\.css|teklocity-brand-[a-f0-9]+\.css)(">)', lambda m:m[1]+name+m[2], html)
        if n != 1: raise ValueError(f'Expected one theme link: {page}, got {n}')
        # Explicit HTML dimensions remain effective even if CSS fails entirely.
        html, n = re.subn(r'<img id="logo"[^>]*>', lambda m: re.sub(r'\s+(?:width|height)="[^"]*"', '', m[0])[:-1].rstrip()+' width="34" height="34">', html)
        if n != 1: raise ValueError(f'Expected one logo: {page}')
        if html.count('</head>') != 1: raise ValueError(f'Unexpected head: {page}')
        html = html.replace('</head>', '<style id="teklocity-brand-fallback">\n'+css+'</style>\n  </head>')
        page.write_bytes(html.encode('utf-8'))
        count += 1
    print(f'PASS: finalized {count} pages, {name}; explicit logo bounds and inline theme fallback')

if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__); p.add_argument('site', type=Path); apply(p.parse_args().site)
