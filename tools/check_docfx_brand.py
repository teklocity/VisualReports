#!/usr/bin/env python3
"""Check generated brand identity, search data and preserved product artwork (not browser acceptance)."""
import json, sys, hashlib, re
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit
ROOT=Path(__file__).resolve().parents[1]
site=Path(sys.argv[1]).resolve()
class Page(HTMLParser):
    def __init__(self): super().__init__(); self.logo=[]; self.icons=[]; self.styles=[]; self.imgs=[]
    def handle_starttag(self, tag, attrs):
        a=dict(attrs)
        if tag=='img':
            self.imgs.append(a)
            if a.get('id')=='logo': self.logo.append(a)
        if tag=='link' and a.get('rel')=='icon': self.icons.append(a)
        if tag=='link' and a.get('rel')=='stylesheet': self.styles.append(a)
css=ROOT/'docs/templates/teklocity/public/main.css'
assert (site/'public/main.css').read_bytes()==css.read_bytes(), 'Theme missing or different'
name = 'teklocity-brand-' + hashlib.sha256(css.read_bytes()).hexdigest()[:16] + '.css'
assert (site/'public'/name).read_bytes()==css.read_bytes(), 'Versioned theme missing or different'
for ext in ('svg','ico','png'):
    assert (site/f'assets/brand/visual-reports.{ext}').read_bytes()==(ROOT/f'src/VisualReports.Designer.Avalonia/Assets/VisualReports.{ext}').read_bytes(), f'Product artwork mismatch: {ext}'
index=json.loads((site/'index.json').read_text(encoding='utf-8-sig'))
for item in ('index.html','articles/programming-guide.html','articles/designer-manual.html'):
    assert item in index, f'Search index missing {item}'
api=[p for p in index if p.startswith('api/')]; assert len(api)>100, 'Search index lacks API pages'
count=0
for f in [site/'index.html',*sorted((site/'articles').glob('*.html')),*sorted((site/'api').glob('*.html'))]:
    # TOC fragments do not have a site header.
    if f.name=='toc.html': continue
    p=Page();p.feed(f.read_text(encoding='utf-8-sig'))
    assert len(p.logo)==1 and len(p.icons)==1, f'Brand header missing: {f}'
    assert (f.parent/p.logo[0]['src']).resolve()==site/'assets/brand/visual-reports.svg', f'Wrong logo: {f}'
    assert (f.parent/p.icons[0]['href']).resolve()==site/'assets/brand/visual-reports.ico', f'Wrong icon: {f}'
    assert p.logo[0].get('alt')=='TEKlocity Visual Reports', f'Missing product identity: {f}'
    assert p.logo[0].get('width') == '34' and p.logo[0].get('height') == '34', f'Unbounded logo: {f}'
    assert any((f.parent/a['href']).resolve()==site/'public'/name for a in p.styles), f'Missing versioned theme: {f}'
    inline = re.findall(r'<style id="teklocity-brand-fallback">\n(.*?)</style>', f.read_text(encoding='utf-8-sig'), re.S)
    assert inline == [css.read_text(encoding='utf-8')], f'Inline theme missing or different: {f}'
    count+=1
home=Page();home.feed((site/'index.html').read_text(encoding='utf-8-sig'))
assert all(x.get('alt','').strip() for x in home.imgs), 'Missing homepage image alternatives'
# WCAG sRGB contrast calculations for explicit custom text colors/surfaces, not all UI states.
def lum(h):
    x=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    return sum(a*b for a,b in zip([.2126,.7152,.0722],[v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in x]))
pairs=[('18374c','ffffff'),('435d70','f2f7fa'),('215e83','ffffff'),('215e83','f2f7fa'),('e5f2fa','182632'),('bfd0dc','223443'),('9ed8f3','182632'),('9ed8f3','223443'),('ffffff','153a56'),('153a56','9ed8f3'),('ffffff','266e96')]
for fg,bg in pairs:
    a,b=sorted([lum(fg),lum(bg)]); ratio=(b+.05)/(a+.05);assert ratio>=4.5,(fg,bg,ratio)
print(f'PASS: branding on {count} content pages; search index {len(index)} entries ({len(api)} API); 3 original artwork files; {len(pairs)} static contrast pairs. Browser acceptance separate.')

# Check the actual JSON consumed by DocFX modern, not just static HTML links.
from check_docfx_nav import verify
verify(site)
