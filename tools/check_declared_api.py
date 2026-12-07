#!/usr/bin/env python3
"""Compare declared CLR API (not just XML comments) with generated DocFX xrefs.
Exact exceptions account for currently omitted implicit/default constructors and
record mechanics. Exceptions are not a compatibility guarantee or a claim that
DocFX documents every generated member. Framework resolution is a separate gate.
"""
import argparse, json, subprocess, shutil, tempfile
from pathlib import Path
from check_api_coverage import references, WIN, BASE
ROOT = Path(__file__).resolve().parents[1]
EXCEPTIONS = ROOT / 'docs/declared-api-exceptions.json'

def verify(inventory, refs, exceptions, projects):
    errors=[]; covered=omitted=0
    if set(inventory) != set(projects): errors.append('Assembly scope mismatch')
    for name in projects:
        ids=set(inventory.get(name, [])); allowed=set(exceptions.get(name, {})); missing=ids-refs.keys()
        unexpected=missing-allowed
        errors.extend(f'{name}: undocumented declared API: {x}' for x in sorted(unexpected))
        # Stale exclusions cannot conceal unrelated API changes.
        errors.extend(f'{name}: exception no longer in declared API: {x}' for x in sorted(allowed-ids))
        covered+=len(ids & refs.keys()); omitted+=len(missing & allowed)
    return errors,covered,omitted

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('site',type=Path);p.add_argument('--portable',action='store_true');p.add_argument('--assembly-dir',type=Path,help='Explicit review inputs, not proof of current compilation');p.add_argument('--evidence',type=Path,required=True);a=p.parse_args()
    projects=[x for x in json.loads(BASE.read_text())['assemblies'] if not(a.portable and x==WIN)]
    exceptions=json.loads(EXCEPTIONS.read_text())['exceptions']
    with tempfile.TemporaryDirectory(prefix='vr-declared-api-') as t:
        folder=Path(t)
        for name in projects:
            choices=([a.assembly_dir/(name+'.dll')] if a.assembly_dir else list((ROOT/'src'/name/'bin/Release').glob(('net10.0-windows*' if name==WIN else 'net10.0')+'/'+name+'.dll')))
            if len(choices)!=1 or not choices[0].is_file(): raise ValueError(f'Expected one assembly: {name}: {choices}')
            shutil.copyfile(choices[0],folder/(name+'.dll'))
        a.evidence=a.evidence.resolve();a.evidence.parent.mkdir(parents=True,exist_ok=True)
        subprocess.run(['dotnet','run','--project',str(ROOT/'tools/VisualReports.ApiInventory'),'-c','Release','--no-restore','--',str(folder),str(a.evidence)],check=True)
        inventory=json.loads(a.evidence.read_text());refs=references(a.site/'xrefmap.yml')
        errors,covered,omitted=verify(inventory,refs,exceptions,projects)
        # The existing XML gate validates real destinations/anchors for known IDs;
        # also check the additional declared APIs when they have an xref.
        from check_api_coverage import check
        extra=sorted(set().union(*map(set,inventory.values())) & refs.keys())
        errors+=check(a.site,{'requiredCommentIds':extra,'assemblies':projects},portable=a.portable,baseline_only=True)[0]
        for e in errors: print(e)
        print(f'{"FAIL" if errors else "PASS"}: {covered} declared IDs linked; {omitted} exact known omissions; {len(errors)} errors. Framework resolution separate.')
        raise SystemExit(bool(errors))
if __name__=='__main__':main()
