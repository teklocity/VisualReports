#!/usr/bin/env python3
"""Build isolated private CI SDK candidates (never publish), then test binary consumers.

Default: official NuGet feeds, current advisory auditing, freshly packed bytes in
an ephemeral feed. Existing committed qualified locks are NOT rewritten. A separate
--frozen-feed mode verifies exact previously qualified packages and restores exact locks.
Offline review disables live advisory fetch only when explicitly requested, and is
never a security PASS. Only run native WinForms pack on Windows.
"""
import argparse, hashlib, json, os, shutil, subprocess, sys, tempfile, time
from contextlib import contextmanager
from pathlib import Path
from xml.etree import ElementTree as ET
ROOT=Path(__file__).resolve().parents[1]
VERSION='1.0.0'
PREVIOUS_VERSION='1.1.0-preview.2'
PARTS=['Core','Charts','Engine','Pdf','Rendering.Skia','Printing.Windows','Preview.Avalonia','Preview.WinForms']
WIN=os.name=='nt'
CONSUMERS=['samples/NuGetSdkHeadlessStable','samples/NuGetAvaloniaPreviewStable','qualification/StableSdk/PdfBoundary','qualification/StableSdk/AvaloniaLifecycle']+(['samples/NuGetWinFormsStable','qualification/StableSdk/WinFormsLifecycle'] if WIN else [])

def execute(args, env=None, cwd=ROOT, timeout=300):
    print('+', ' '.join(map(str,args)),flush=True)
    subprocess.run([str(x) for x in args],cwd=cwd,env=env,check=True,timeout=timeout)

def isolated_build_env():
    """Keep build-only processes from retaining the disposable NuGet cache."""
    env=os.environ.copy()
    # Avalonia.BuildServices 11.3.2 documents this build-time telemetry opt-out.
    env['AVALONIA_TELEMETRY_OPTOUT']='1'
    env['MSBUILDDISABLENODEREUSE']='1'
    env['DOTNET_CLI_USE_MSBUILD_SERVER']='0'
    env['UseSharedCompilation']='false'
    return env

@contextmanager
def isolated_workspace():
    """Retry transient Windows file locks; never report success with failed cleanup."""
    workspace=tempfile.TemporaryDirectory(prefix='vr-sdk-ci-')
    try:
        yield Path(workspace.name)
    finally:
        for attempt in range(6):
            try:
                workspace.cleanup()
                break
            except PermissionError as exc:
                if not WIN or getattr(exc,'winerror',None) not in (5,32,33) or attempt==5:
                    raise
                print(f'Workspace cleanup retry {attempt+1}/5: {exc}',flush=True)
                time.sleep(2**attempt)

def compare_locks(old,new):
    """Allow only contentHash delta for freshly packed first-party CI bytes."""
    def normalize(obj, historical):
        obj=json.loads(json.dumps(obj))
        for graph in obj['dependencies'].values():
            for id,dep in graph.items():
                if id.casefold().startswith('teklocity.visualreports.'):
                    expected=PREVIOUS_VERSION if historical else VERSION
                    assert dep.get('resolved')==expected, (id,dep)
                    dep['resolved']=VERSION
                    if 'requested' in dep:
                        assert dep['requested']==f'[{expected}, {expected}]', (id,dep)
                        dep['requested']=f'[{VERSION}, {VERSION}]'
                    dep.pop('contentHash',None)
                    for name,value in dep.get('dependencies',{}).items():
                        if name.casefold().startswith('teklocity.visualreports.'):
                            assert value==expected, (name,value)
                            dep['dependencies'][name]=VERSION
        return obj
    if normalize(old,True)!=normalize(new,False):raise ValueError('SDK version promotion changed dependency graph, third-party versions or hashes')

def config(path,feed,third):
    # Prevent dependency confusion: private IDs resolve only to the ephemeral/verified feed.
    x=ET.Element('configuration'); ps=ET.SubElement(x,'packageSources');ET.SubElement(ps,'clear');ET.SubElement(ps,'add',key='private-sdk',value=str(feed));ET.SubElement(ps,'add',key='approved-third-party',value=third)
    mapping=ET.SubElement(x,'packageSourceMapping'); a=ET.SubElement(mapping,'packageSource',key='private-sdk');ET.SubElement(a,'package',pattern='TEKlocity.VisualReports.*');a=ET.SubElement(mapping,'packageSource',key='approved-third-party');ET.SubElement(a,'package',pattern='*')
    if third.startswith('https://'):
        audit=ET.SubElement(x,'auditSources');ET.SubElement(audit,'clear');ET.SubElement(audit,'add',key='nuget-security',value='https://data.nuget.org/v3/index.json')
    ET.ElementTree(x).write(path,encoding='utf-8',xml_declaration=True)

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--candidate-feed-output',type=Path,help='Copy verified local candidate packages to a NEW directory only');p.add_argument('--frozen-feed',type=Path);p.add_argument('--third-party-source',default='https://api.nuget.org/v3/index.json');p.add_argument('--offline-review',action='store_true');p.add_argument('--evidence',type=Path,required=True);p.add_argument('--gui',action='store_true',help='Run actual desktop GUI smoke in available session; Linux requires xvfb-run');a=p.parse_args()
    evidence=a.evidence.resolve();evidence.mkdir(parents=True,exist_ok=True)
    audit=['-p:NuGetAudit=false'] if a.offline_review else ['-p:NuGetAudit=true','-p:NuGetAuditMode=all','-p:NuGetAuditLevel=low','-p:TreatWarningsAsErrors=true']
    if a.offline_review:print('OFFLINE REVIEW ONLY — no current advisory clearance',flush=True)
    with isolated_workspace() as t:
        feed=t/'feed';feed.mkdir();cfg=t/'NuGet.Config';env=isolated_build_env()
        # Fresh candidate builds/restores have a private cache. For an explicitly
        # offline frozen review, the caller may supply an already populated cache.
        if not (a.frozen_feed and a.offline_review):env['NUGET_PACKAGES']=str(t/'packages')
        parts=PARTS if WIN or a.frozen_feed else PARTS[:-1]
        if a.frozen_feed:
            manifest=a.frozen_feed/'SHA256SUMS.txt'; expected={}
            for line in manifest.read_text().splitlines():
                hash,name=line.strip().split(maxsplit=1);expected[name.lstrip('*')]=hash.lower()
            for name in parts:
                f=f'TEKlocity.VisualReports.{name}.{VERSION}.nupkg';src=a.frozen_feed/f
                if hashlib.sha256(src.read_bytes()).hexdigest()!=expected[f]:raise ValueError(f'Frozen package mismatch {f}')
                shutil.copyfile(src,feed/f)
        config(cfg,feed,a.third_party_source)
        if not a.frozen_feed:
            for name in parts:
                proj=ROOT/'src'/f'VisualReports.{name}'/f'VisualReports.{name}.csproj'
                # Pack with matching restore properties; no --no-restore after an ordinary build.
                execute(['dotnet','pack',proj,'-c','Release','-o',feed,'-p:VisualReportsSdkPackaging=true',f'-p:VisualReportsSdkVersion={VERSION}','-p:VisualReportsWinFormsPrivatePack=true',f'-p:RestoreConfigFile={cfg}',*audit],env)
        execute(['dotnet','run','--project','tools/VisualReports.PackageVerifier','-c','Release',f'-p:RestoreConfigFile={cfg}',*audit,'--',feed,ROOT,VERSION,*(['--include-winforms'] if 'Preview.WinForms' in parts else [])],env)
        (evidence/'package-fingerprints.json').write_text(json.dumps({p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(feed.glob('*.nupkg'))},indent=2))
        shutil.copyfile(ROOT/'Directory.Build.props',t/'Directory.Build.props')
        shutil.copyfile(ROOT/'global.json',t/'global.json')
        for i,rel in enumerate(CONSUMERS):
            source=ROOT/rel;dest=t/f'consumer-{i}';dest.mkdir();
            for f in source.iterdir():
                if f.is_file() and f.suffix in ('.cs','.csproj','.json'):shutil.copyfile(f,dest/f.name)
            project=next(dest.glob('*.csproj'));lock=dest/'packages.lock.json';old=json.loads((dest/'packages.preview2-baseline.json').read_text(encoding='utf-8-sig'))
            if not a.frozen_feed:lock.unlink(missing_ok=True)
            elif not lock.exists():raise ValueError('Exact candidate lock required for frozen-feed mode')
            execute(['dotnet','restore',project,'--configfile',cfg,*audit,*(['--locked-mode'] if a.frozen_feed else ['--use-lock-file'])],env)
            compare_locks(old,json.loads(lock.read_text(encoding='utf-8-sig')))
            execute(['dotnet','restore',project,'--locked-mode','--configfile',cfg,*audit],env)
            execute(['dotnet','build',project,'-c','Release','--no-restore','--warnaserror'],env)
            shutil.copyfile(lock,evidence/(source.name+'-lock.json'))
            if source.name=='NuGetSdkHeadlessStable':
                out=evidence/'sdk-sample.pdf';execute(['dotnet','run','--project',project,'-c','Release','--no-build','--',out],env);assert out.read_bytes().startswith(b'%PDF-')
            elif source.name=='PdfBoundary':execute(['dotnet','run','--project',project,'-c','Release','--no-build'],env)
            elif a.gui and source.name!='WinFormsLifecycle':
                e=env.copy();e['LIBGL_ALWAYS_SOFTWARE']='1';prefix=[] if WIN else ['xvfb-run','-a']
                result=evidence/(source.name+'-gui.txt')
                if source.name=='NuGetAvaloniaPreviewStable':e['VR_NUGET_AVALONIA_SMOKE_OUTPUT']=str(result)
                elif source.name=='NuGetWinFormsStable':e['VR_NUGET_WINFORMS_SMOKE_OUTPUT']=str(result)
                # lifecycle harness reports exit status itself.
                execute(prefix+['dotnet','run','--project',project,'-c','Release','--no-build'],e,timeout=120)
                if source.name!='AvaloniaLifecycle' and not result.read_text().startswith('PASS'):raise ValueError(f'GUI smoke failed: {result}')
            else:print(f'GUI NOT RUN: {source.name}; compiled only',flush=True)
        if a.candidate_feed_output:
            output=a.candidate_feed_output.resolve();output.mkdir(parents=True,exist_ok=False)
            for package in feed.glob('*.nupkg'):shutil.copy2(package,output/package.name)
            (output/'SHA256SUMS.txt').write_text(''.join(f'{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}\n' for p in sorted(output.glob('*.nupkg'))))
    print('PASS: isolated package inventory, consumer checks and workspace cleanup; no artifact publication or signing approval',flush=True)

if __name__=='__main__':main()
