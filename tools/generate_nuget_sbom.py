#!/usr/bin/env python3
"""Generate one CycloneDX resolved NuGet graph BOM for each project target.

Not an installed payload/runtime file inventory or license/security clearance.
Inputs must be the actual current restore/publish project.assets.json files.
"""
import argparse, base64, json, re
from pathlib import Path, PureWindowsPath
from urllib.parse import quote

def generate(assets, target):
    graph=assets['targets'][target]; libraries=assets['libraries']; root_name=assets['project']['restore']['projectName']; root_version=assets['project'].get('version','1.0.0'); tfm=target.split('/')[0]; rootref='project:'+root_name+'@'+root_version
    byname={k.rsplit('/',1)[0].casefold():k for k in graph}; components=[]; refs={}; edges={}
    for key,item in sorted(graph.items()):
        lib=libraries[key];name,version=key.rsplit('/',1);kind=lib['type'];assert kind in ('package','project'),(key,kind)
        ref=('pkg:nuget/'+quote(name,safe='')+'@'+quote(version,safe='')) if kind=='package' else 'project:'+name+'@'+version
        comp={'type':'library','bom-ref':ref,'name':name,'version':version}
        if kind=='package':
            comp['purl']=ref
            digest=base64.b64decode(lib['sha512'],validate=True);assert len(digest)==64,key
            comp['hashes']=[{'alg':'SHA-512','content':digest.hex()}]
        else:comp['properties']=[{'name':'visualreports:source','value':'project-reference'}]
        refs[key]=ref;components.append(comp)
    for key,item in graph.items():
        dep=[]
        for name in item.get('dependencies',{}):
            if name.casefold() not in byname:raise ValueError(f'Unresolved dependency in {key}: {name}')
            dep.append(refs[byname[name.casefold()]])
        edges[refs[key]]=sorted(set(dep))
    fw=assets['project']['frameworks'][tfm];direct=list(fw.get('dependencies',{})); pr=assets['project']['restore']['frameworks'][tfm].get('projectReferences',{})
    direct += [PureWindowsPath(x).stem if "\\" in x else Path(x).stem for x in pr]
    edges[rootref]=sorted({refs[byname[n.casefold()]] for n in direct if n.casefold() in byname})
    # Direct unresolved entries can be framework-pruned; report rather than silently claiming completeness.
    omitted=sorted(n for n in direct if n.casefold() not in byname)
    return {'bomFormat':'CycloneDX','specVersion':'1.6','version':1,'metadata':{'component':{'type':'application','bom-ref':rootref,'name':root_name,'version':root_version},'properties':[{'name':'visualreports:scope','value':'resolved NuGet project graph; not final installed payload, framework runtime pack or license clearance'},{'name':'visualreports:target','value':target},{'name':'visualreports:directNotInTarget','value':json.dumps(omitted)}]},'components':components,'dependencies':[{'ref':r,'dependsOn':d} for r,d in sorted(edges.items())]}

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('assets',type=Path);p.add_argument('output',type=Path);a=p.parse_args();data=json.loads(a.assets.read_text(encoding='utf-8-sig'));assert data.get('targets') and 'libraries' in data
    a.output.mkdir(parents=True,exist_ok=True)
    for t in data['targets']:
        bom=generate(data,t);name=re.sub(r'[^A-Za-z0-9_.-]','-',data['project']['restore']['projectName']+'-'+t)+'.cdx.json';(a.output/name).write_text(json.dumps(bom,indent=2)+'\n');print(f'PASS resolved graph {name}: {len(bom["components"])} components')
