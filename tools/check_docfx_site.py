#!/usr/bin/env python3
"""Verify that DocFX produced a navigable *full* site, not just an index.

Run after `docfx docs/docfx.json` on a machine with the DocFX tool installed.
The offline link preflight is separate and intentionally not treated as a site build.
"""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import unquote, urlsplit
import sys
import argparse
import json

root = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('site', nargs='?', type=Path, default=root / 'docs/_site')
parser.add_argument('--portable', action='store_true')
args = parser.parse_args()
site = args.site.resolve()
errors: list[str] = []

expected = {"landing page": "index.html"}
for p in (root / 'docs/articles').glob('*.md'):
    expected[p.stem] = 'articles/' + p.stem + '.html'
for p in (root / 'docs/assets').rglob('*'):
    if p.is_file(): expected[p.name] = 'assets/' + p.relative_to(root/'docs/assets').as_posix()
for description, relative in expected.items():
    target = site / relative
    if not target.is_file() or target.stat().st_size < 150:
        errors.append(f"missing or empty {description}: {relative}")

api = site / "api"
api_pages = [p for p in api.glob("*.html") if p.is_file() and p.stat().st_size >= 150] if api.is_dir() else []
if not api_pages:
    errors.append("no generated API reference HTML under api/; metadata may not have built")
else:
    spec = json.loads((root / 'docs/api-coverage-baseline.json').read_text(encoding='utf-8'))
    for namespace in spec['assemblies']:
        if args.portable and namespace == 'VisualReports.Preview.WinForms': continue
        # Namespace types may live in a different namespace; baseline member check
        # verifies exact xref IDs, not guessed filenames. This is a coarse smoke check.
        if namespace in ('VisualReports.Designer.Avalonia', 'VisualReports.Designer.Model'): continue
        if not any(namespace.lower() in page.name.lower() for page in api_pages):
            errors.append(f"no generated API page for {namespace}")

# A successful DocFX process can still emit broken local links; check the generated
# pages and static assets rather than treating the presence of an index as success.
class HtmlRefs(HTMLParser):
    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.refs: list[str] = []
        self.anchors: set[str] = set()

    def handle_starttag(self, tag: str, attrs: list[tuple[str, str | None]]) -> None:
        attributes = dict(attrs)
        for key in ("href", "src"):
            if attributes.get(key):
                self.refs.append(attributes[key])  # type: ignore[arg-type]
        if attributes.get("id"):
            self.anchors.add(attributes["id"])  # type: ignore[arg-type]
        if tag == "a" and attributes.get("name"):
            self.anchors.add(attributes["name"])  # type: ignore[arg-type]


pages: dict[Path, HtmlRefs] = {}
for page in site.rglob("*.html"):
    parsed = HtmlRefs()
    parsed.feed(page.read_text(encoding="utf-8"))
    pages[page.resolve()] = parsed

links_checked = 0
for page, parsed in pages.items():
    for ref in parsed.refs:
        split = urlsplit(ref)
        if split.scheme or split.netloc or ref.startswith(("//", "data:", "mailto:")):
            continue
        target_path = unquote(split.path)
        if not target_path and not split.fragment:
            continue
        target = (site / target_path.lstrip("/")) if target_path.startswith("/") else (page.parent / target_path)
        if target_path.endswith("/"):
            target = target / "index.html"
        target = target.resolve()
        if not target.is_relative_to(site):
            errors.append(f"local link escapes the generated site: {page.relative_to(site)} -> {ref}")
            continue
        if not target.is_file():
            errors.append(f"broken generated local link: {page.relative_to(site)} -> {ref}")
            continue
        links_checked += 1
        if split.fragment and target.suffix.lower() == ".html":
            other = pages.get(target)
            if other and unquote(split.fragment) not in other.anchors:
                errors.append(f"broken generated fragment: {page.relative_to(site)} -> {ref}")

if errors:
    print("DocFX website verification FAILED:", file=sys.stderr)
    for error in errors:
        print(" - " + error, file=sys.stderr)
    sys.exit(1)
print(f"PASS: DocFX website: {len(expected)} landing/article HTML pages and "
      f"{len(api_pages)} API HTML pages and {links_checked} valid local links, "
      f"scope={'portable' if args.portable else 'full'} (member coverage is a separate gate).")
