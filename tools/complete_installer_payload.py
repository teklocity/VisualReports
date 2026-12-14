"""Source-controlled private installer payload attribution; writes only generated payload/evidence."""
import csv, hashlib, json, sys, zipfile
from pathlib import Path

def sha(p):
    with p.open('rb') as f: return hashlib.file_digest(f,'sha256').hexdigest()
def digest(b): return hashlib.sha256(b).hexdigest()
def load(p): return json.loads(p.read_text(encoding='utf-8-sig'))
def require(ok,msg):
    if not ok: raise ValueError(msg)
def inventory(root):
    return {p.relative_to(root).as_posix():sha(p) for p in sorted(root.rglob('*')) if p.is_file()}
def runtime_index(packages):
    idx={}; docs={}
    for p in sorted(packages):
        with zipfile.ZipFile(p) as z:
            require(z.testzip() is None,f'CRC {p}')
            for n in z.namelist():
                if n.startswith('runtimes/win-x64/') and not n.endswith('/'):
                    idx.setdefault(n.rsplit('/',1)[-1].casefold(),[]).append((p.name,n,digest(z.read(n))))
                elif '/' not in n and ('license' in n.lower() or 'notice' in n.lower()):
                    docs.setdefault(p.name,{})[n]=z.read(n)
        require(any('license' in n.lower() for n in docs.get(p.name,{})),f'No supplier license {p}')
    return idx,docs

def match(files,idx):
    rows=[]; used=set()
    for name,h in files.items():
        candidates=idx.get(name.rsplit('/',1)[-1].casefold(),[])
        if not candidates: continue
        matches=[(p,n) for p,n,v in candidates if h==v]
        require(matches,f'Runtime named file differs from supplier archive: {name}')
        for p,n in matches: used.add(p); rows.append({'file':name,'sha256':h,'package':p,'entry':n})
    return rows,used

def graph(b):
    return sorted((x['purl'],tuple((h['alg'],h['content']) for h in x.get('hashes',[]))) for x in b['components'] if 'purl' in x)

def complete(source,evidence,kit,cache,sdkzip):
    with (kit/'Expected-Packages.csv').open(encoding='utf-8-sig', newline='') as f:
        expected=list(csv.DictReader(f))
    packs=[]
    for r in expected:
        id=r['package_id'].lower(); ver=r['version']; p=cache/id/ver/f'{id}.{ver}.nupkg'
        if id.startswith('microsoft.') and id.endswith('.app.runtime.win-x64'):
            require(p.is_file() and sha(p)==r['sha256'].lower(),f'Runtime package identity {p}'); packs.append(p)
    require(len(packs)==3,'Expected exactly three runtime packs')
    idx,docs=runtime_index(packs)
    hostprefix='packs/Microsoft.NETCore.App.Host.win-x64/10.0.16/'
    sdkdocs={}; host=[]
    with zipfile.ZipFile(sdkzip) as z:
        for n in z.namelist():
            if n.endswith('/'): continue
            if n.startswith(hostprefix): host.append({'entry':n,'sha256':digest(z.read(n))})
            if n in ('LICENSE.txt','ThirdPartyNotices.txt') or (n.startswith(hostprefix) and any(t in n.rsplit('/',1)[-1].lower() for t in ('license','notice','copyright'))): sdkdocs[n]=z.read(n)
    require(any(r['entry'].endswith('/apphost.exe') for r in host),'SDK apphost template absent')
    require('LICENSE.txt' in sdkdocs and 'ThirdPartyNotices.txt' in sdkdocs,'SDK root legal files absent')
    # The two SDK root legal files were collected independently during Step 20B.
    for n in ('LICENSE.txt','ThirdPartyNotices.txt'):
        require(digest(sdkdocs[n])==sha(kit/'Supplier-SDK-Legal'/n),f'SDK legal mismatch {n}')
    hosted=load(kit/'Hosted'/'windows-payload-preflight.json'); current=load(evidence/'windows-payload-preflight.json')
    require(current['status']=='PASS_SCOPED_ONLY','Current preflight failed')
    results={}
    for app in ('Designer','Dashboard'):
        a=current['apps'][app]; b=hosted['apps'][app]
        require(a['packages']==b['packages'],f'{app} hosted dependency identity mismatch')
        for k in ('included_frameworks','runtime_packs','runtime_files'):
            require(a['serviced_runtime'][k]==b['serviced_runtime'][k],f'{app} hosted {k} mismatch')
        asm='VisualReports.Designer.Avalonia' if app=='Designer' else 'VisualReports.Example.PrintPreview'
        bom=f'{asm}-net10.0-win-x64.cdx.json'
        require(graph(load(evidence/'SBOM'/bom))==graph(load(kit/'Hosted'/bom)),f'{app} SBOM package/hash mismatch')
        # Compare package archives from exact RID restore graph, not only the SBOM identifiers.
        assets=load(evidence/f'{app}-assets.json')
        approved={(r['package_id'].lower(),r['version']):r['sha256'].lower() for r in expected}
        for key,v in assets['libraries'].items():
            if v['type']!='package': continue
            id,ver=key.lower().rsplit('/',1); p=cache/v['path']/f'{id}.{ver}.nupkg'
            require((id,ver) in approved and p.is_file() and sha(p)==approved[id,ver],f'{app} unapproved package bytes {key}')
        folder=source/'artifacts/installer/publish'/app
        before=inventory(folder)
        # Bind the earlier verifier output to the exact files being packaged.
        for n, item in {**a['files'], **a['serviced_runtime']['runtime_files']}.items():
            require(before.get(n)==item['sha256'] and (folder/n).stat().st_size==item['size'],
                    f'{app} preflight fingerprint mismatch: {n}')
        rows,used=match(before,idx)
        for name in ('System.Private.CoreLib.dll','coreclr.dll','hostfxr.dll','hostpolicy.dll'):
            require(any(r['file']==name and r['package'].startswith('microsoft.netcore.') for r in rows),f'{app} unmapped {name}')
        # Only actual included/matched runtime packs are attributed. Root SDK legal text covers host template evidence.
        legal=folder/'Runtime-Legal'; require(not legal.exists(),'Unexpected pre-existing Runtime-Legal'); legal.mkdir()
        documents=[]
        for p in sorted(used):
            for n,data in docs[p].items():
                dest=legal/p/n; dest.parent.mkdir(exist_ok=True); dest.write_bytes(data)
                documents.append({'file':dest.relative_to(folder).as_posix(),'supplier':p,'entry':n,'sha256':digest(data)})
        for n,data in sdkdocs.items():
            dest=legal/'SDK-10.0.405'/n; dest.parent.mkdir(parents=True,exist_ok=True); dest.write_bytes(data)
            documents.append({'file':dest.relative_to(folder).as_posix(),'supplier':'Verified Windows SDK ZIP','entry':n,'sha256':digest(data)})
        record={'app':app,'matchedRuntimeFiles':rows,'matchedRuntimePacks':sorted(used),'documents':documents,'sdkHostTemplateFiles':host,'generatedApphostSha256':before[asm+'.exe'],'scope':'Exact runtime archive file matches; apphost transformed by SDK, not a raw template hash match; no legal clearance.'}
        (legal/'Runtime-Attribution.json').write_text(json.dumps(record,indent=2)+'\n',encoding='utf-8')
        after=inventory(folder)
        require(all(after.get(k)==v for k,v in before.items()),'Original publish files changed during attribution')
        require(set(after)-set(before)=={d['file'] for d in documents}|{'Runtime-Legal/Runtime-Attribution.json'},'Unexpected packaging delta')
        with (evidence/f'{app}-payload.csv').open('w',newline='',encoding='utf-8') as f:
            w=csv.writer(f); w.writerow(['File','Bytes','Hash']); w.writerows((n.replace('/','\\'),(folder/n).stat().st_size,h) for n,h in after.items())
        results[app]={'files':len(after),'supplierMatches':len(rows),'legalDocuments':len(documents),'hostedMainFileComparison':{k:{'hosted':v['sha256'],'current':a['files'][k]['sha256'],'equal':v['sha256']==a['files'][k]['sha256']} for k,v in b['files'].items()},'resolvedPackageHashMatch':True}
    (evidence/'runtime-attribution-summary.json').write_text(json.dumps(results,indent=2)+'\n')
    # Exact existing recipe legal map. No source or recipe edits.
    m={'LICENSE':'LICENSE','NOTICE':'NOTICE','Legal/ANGLE-LICENSE.txt':'third_party/licenses/ANGLE-LICENSE.txt','Legal/MIT-LICENSE.txt':'third_party/licenses/MIT-LICENSE.txt','Legal/THIRD-PARTY-NOTICES.md':'third_party/THIRD-PARTY-NOTICES.md','Legal/NORTHWIND-NOTICE.md':'third_party/NORTHWIND-NOTICE.md','Legal/NORTHWIND-LEGACY-PORTRAITS-NOTICE.md':'third_party/NORTHWIND-LEGACY-PORTRAITS-NOTICE.md','Legal/OSS-NUGET-DEPENDENCY-INVENTORY-20261110.csv':'engineering/OSS-NUGET-DEPENDENCY-INVENTORY-20261110.csv','Legal/vendor-inventory.json':'third_party/licenses/vendor-inventory.json','Legal/VENDOR-NOTICE-SUPPLEMENT.md':'third_party/VENDOR-NOTICE-SUPPLEMENT.md'}
    for p in (source/'third_party/licenses/vendor').glob('*'):
        if p.is_file(): m['Legal/Vendor/'+p.name]=p.relative_to(source).as_posix()
    with (evidence/'legal-payload.csv').open('w',newline='',encoding='utf-8') as f:
        w=csv.writer(f);w.writerow(['File','Hash']);w.writerows((n,sha(source/p)) for n,p in sorted(m.items()))
    print('PASS: hosted graph/runtime reconciliation, exact supplier notices and final staged inventories')

if __name__=='__main__': complete(*map(Path,sys.argv[1:]))
