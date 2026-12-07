#!/usr/bin/env python3
"""Actual browser qualification, after the DocFX finalizer. Requires Playwright Chromium.
Serves only the generated site on loopback, tests nested deployment paths.
"""
import argparse, functools, http.server, threading
from pathlib import Path
from playwright.sync_api import sync_playwright

p=argparse.ArgumentParser(description=__doc__)
p.add_argument('site', type=Path)
p.add_argument('--evidence', type=Path, default=Path('artifacts/qa/docfx-browser'))
a=p.parse_args(); site=a.site.resolve(); a.evidence.mkdir(parents=True,exist_ok=True)
class Handler(http.server.SimpleHTTPRequestHandler):
    def translate_path(self, path):
        # Exercise project-subpath deployment, as on GitHub Pages.
        if not path.startswith('/VisualReports/'):
            return str(site/'__not_found__')
        return super().translate_path(path.removeprefix('/VisualReports'))
    def log_message(self,*args): pass
with http.server.ThreadingHTTPServer(('127.0.0.1',0),functools.partial(Handler,directory=str(site))) as server:
    threading.Thread(target=server.serve_forever,daemon=True).start()
    base=f'http://127.0.0.1:{server.server_port}/VisualReports/'
    try:
        with sync_playwright() as pw:
            browser=pw.chromium.launch()
            for width,height in [(1440,900),(768,1024),(390,844),(320,720)]:
                for theme in ('light','dark'):
                    page=browser.new_page(viewport={'width':width,'height':height})
                    page.add_init_script(f"localStorage.setItem('theme', '{theme}')")
                    failed=[]
                    page.on('response',lambda r: failed.append(f'{r.status}: {r.url}') if r.status>=400 and r.url.startswith(base) else None)
                    page.goto(base,wait_until='networkidle')
                    page.wait_for_function("document.querySelector('#search-query') && !document.querySelector('#search-query').disabled")
                    assert page.locator('html').get_attribute('data-bs-theme')==theme
                    logo=page.locator('#logo').bounding_box(); hero=page.locator('.tk-hero').bounding_box()
                    assert logo and hero and abs(logo['width']-34)<1 and abs(logo['height']-34)<1 and logo['y']+logo['height']<=hero['y']+1, (width,theme,logo,hero)
                    assert page.locator('.tk-hero').evaluate('(e)=>getComputedStyle(e).display')=='grid'
                    assert page.evaluate('document.documentElement.scrollWidth')<=width+1
                    assert not failed,failed
                    page.screenshot(path=str(a.evidence/f'home-{width}-{theme}.png'))
                    if width==1440 and theme=='light':
                        search=page.locator('#search-query'); search.fill('PrintSection'); search.press('Enter')
                        page.wait_for_function("document.querySelector('#search-results')?.innerText.toLowerCase().includes('printsection')",timeout=30000)
                        page.screenshot(path=str(a.evidence/'search.png'))
                    page.close()
            # The previous navbar had category nodes with no href; modern renders only two levels.
            # Open every menu entry and verify the real destination under the GitHub project subpath.
            from check_docfx_nav import EXPECTED
            for name, relative in EXPECTED.items():
                page=browser.new_page(viewport={'width':1440,'height':900})
                page.goto(base,wait_until='networkidle')
                menu=page.locator('#navbar').get_by_role('button',name='Product guides')
                menu.click()
                link=page.locator('#navbar .dropdown-menu').get_by_role('link',name=name,exact=True)
                assert link.is_visible(),name
                assert link.get_attribute('href')==base+relative, (name,link.get_attribute('href'))
                page.screenshot(path=str(a.evidence/'product-guides-menu.png'))
                link.click()
                page.wait_for_url(base+relative)
                assert page.locator('article h1').is_visible(),relative
                page.close()
            # CSS delivery failure: inline fallback must keep the full layout working.
            page=browser.new_page(viewport={'width':1440,'height':900})
            page.route('**/public/teklocity-brand-*.css',lambda route:route.abort())
            page.goto(base,wait_until='networkidle')
            assert page.locator('.tk-hero').evaluate('(e)=>getComputedStyle(e).display')=='grid'
            assert abs(page.locator('#logo').bounding_box()['width']-34)<1
            page.close()
            for relative in ('articles/programming-guide.html','api/VisualReports.Core.ReportDefinition.html'):
                page=browser.new_page(viewport={'width':1440,'height':900});resp=page.goto(base+relative,wait_until='networkidle');assert resp.status==200,relative;assert abs(page.locator('#logo').bounding_box()['width']-34)<1;page.close()
            browser.close()
        print('PASS: served-site browser layout, both themes, search, nested paths and CSS-failure fallback')
    finally: server.shutdown()
