#!/usr/bin/env python3
"""Fail closed on missing public/protected API references and broken xref destinations.

Baseline is a versioned inventory of known API IDs, including synthesized public
record properties. Current compiled XML inventories add documented new members.
Non-public XML exclusions are exact, reviewed IDs; this is not an ABI verifier.
"""
import argparse, json, re, sys, xml.etree.ElementTree as ET
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit, unquote
ROOT = Path(__file__).resolve().parents[1]
BASE = ROOT / 'docs/api-coverage-baseline.json'
WIN = 'VisualReports.Preview.WinForms'

def required(spec, portable=False):
    return {x for x in spec['requiredCommentIds'] if not (portable and x.split(':',1)[1].startswith(WIN+'.'))}

def references(path):
    # DocFX xrefmap is generated in a predictable block-list shape. Fail closed
    # if a record has a commentId but no href; do not depend on PyYAML.
    refs = {}; row = {}
    def save():
        id = row.get('commentId')
        if id and id.startswith(('T:','M:','P:','F:','E:')):
            if not row.get('href'): raise ValueError(f'No href for {id}')
            if id in refs and refs[id] != row['href']: raise ValueError(f'Duplicate xref {id}')
            refs[id] = row['href']
    for line in path.read_text(encoding='utf-8-sig').splitlines():
        if line.startswith('- uid:'):
            save(); row={}
        m = re.fullmatch(r'  (commentId|href): (.+)',line)
        if m: row[m[1]]=m[2].strip().strip('"\'')
    save(); return refs

class Anchors(HTMLParser):
    def __init__(self): super().__init__(); self.ids=set()
    def handle_starttag(self, tag, attrs):
        for k,v in attrs:
            if k=='id' or (tag=='a' and k=='name'): self.ids.add(v)

def check(site, spec, portable=False, xml_dir=None, baseline_only=False):
    errors=[]; expected=required(spec,portable)
    projects=[p for p in spec['assemblies'] if not(portable and p==WIN)]
    if not baseline_only:
        for name in projects:
            tfm='net10.0-windows' if name==WIN else 'net10.0'
            # Windows output framework includes a platform version in some SDKs.
            choices=list((ROOT/'src'/name/'bin/Release').glob(f'{tfm}*/{name}.xml')) if xml_dir is None else list(xml_dir.glob(f'{name}.xml'))
            if name != WIN: choices=[p for p in choices if xml_dir is not None or p.parent.name=='net10.0']
            if len(choices)!=1:
                errors.append(f'{name}: expected one current Release XML inventory, found {len(choices)}'); continue
            try:
                doc=ET.parse(choices[0]); actual_name=doc.findtext('./assembly/name')
                if actual_name!=name: errors.append(f'{name}: XML assembly identity mismatch'); continue
                expected.update(m.attrib['name'] for m in doc.findall('./members/member') if m.attrib['name'] not in spec['nonPublicXmlExceptions'])
            except Exception as e: errors.append(f'{name}: XML inventory failed: {e}')
    try: refs=references(site/'xrefmap.yml')
    except Exception as e: return errors+[str(e)],len(expected),0
    pages={}
    for id in sorted(expected):
        if id not in refs: errors.append(f'Missing API: {id}'); continue
        href=urlsplit(refs[id]); target=(site/unquote(href.path)).resolve()
        if href.scheme or href.netloc or not target.is_relative_to(site.resolve()) or not target.is_file() or target.stat().st_size<150:
            errors.append(f'Invalid API destination: {id} -> {refs[id]}'); continue
        if href.fragment:
            if target not in pages:
                p=Anchors(); p.feed(target.read_text(encoding='utf-8'));pages[target]=p.ids
            if unquote(href.fragment) not in pages[target]: errors.append(f'Missing API anchor: {id} -> {refs[id]}')
    return errors,len(expected),len(expected & refs.keys())

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('site',type=Path);p.add_argument('--portable',action='store_true');p.add_argument('--xml-dir',type=Path);p.add_argument('--baseline-only',action='store_true',help='Review draft only; no fresh XML inventory. NOT full qualification.');a=p.parse_args()
    spec=json.loads(BASE.read_text(encoding='utf-8'))
    errors,n,found=check(a.site,spec,a.portable,a.xml_dir,a.baseline_only)
    print(f'{"FAIL" if errors else "PASS"}: API inventory {found}/{n} IDs; scope={"portable" if a.portable else "all 11 projects"}; {"baseline only, review draft" if a.baseline_only else "baseline + current compiled XML"}')
    for e in errors: print(e,file=sys.stderr)
    sys.exit(bool(errors))
