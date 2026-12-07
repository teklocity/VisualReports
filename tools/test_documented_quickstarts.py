#!/usr/bin/env python3
"""Compile and run the complete C# snippets in README and programming guide."""
import argparse,re,subprocess,tempfile
from pathlib import Path
from xml.etree import ElementTree as ET
ROOT=Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser();p.add_argument('--configfile');p.add_argument('--offline-review',action='store_true');a=p.parse_args()
for rel in ['README.md','docs/articles/programming-guide.md']:
    snippet=re.findall(r'```csharp\n(.*?)\n```',(ROOT/rel).read_text(),re.S)[0]
    with tempfile.TemporaryDirectory(prefix='vr-quickstart-') as t:
        root=Path(t);proj=ET.Element('Project',Sdk='Microsoft.NET.Sdk');pg=ET.SubElement(proj,'PropertyGroup')
        for key,value in {'OutputType':'Exe','TargetFramework':'net10.0','ImplicitUsings':'enable','Nullable':'enable','TreatWarningsAsErrors':'true'}.items():ET.SubElement(pg,key).text=value
        items=ET.SubElement(proj,'ItemGroup')
        for name in ['Core','Engine','Pdf']:ET.SubElement(items,'ProjectReference',Include=str(ROOT/'src'/f'VisualReports.{name}'/f'VisualReports.{name}.csproj'))
        ET.ElementTree(proj).write(root/'Quickstart.csproj');(root/'Program.cs').write_text(snippet+'\n')
        restore=['dotnet','restore','Quickstart.csproj']+(['--configfile',a.configfile] if a.configfile else [])+(['-p:NuGetAudit=false'] if a.offline_review else ['-p:NuGetAudit=true','-p:NuGetAuditMode=all','-p:NuGetAuditLevel=low','-p:TreatWarningsAsErrors=true'])
        subprocess.run(restore,cwd=root,check=True);subprocess.run(['dotnet','run','--project','Quickstart.csproj','-c','Release','--no-restore'],cwd=root,check=True)
        pdf=(root/'Greetings.pdf').read_bytes()
        if not pdf.startswith(b'%PDF-') or not pdf.rstrip().endswith(b'%%EOF') or len(pdf)<900:raise ValueError(f'Invalid quickstart output: {rel}')
        print(f'PASS {rel}: exact published snippet, {len(pdf)} PDF bytes',flush=True)
