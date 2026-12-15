# PRIVATE - common release preflight; no Git writes, SDK extraction, application publish or installer output.
[CmdletBinding()]
param(
 [Parameter(Mandatory=$true)][string]$ReferenceRoot,
 [Parameter(Mandatory=$true)][string]$SdkArchive,
 [Parameter(Mandatory=$true)][string]$Evidence,
 [string]$Python='',
 [string]$ISCC=''
)
$ErrorActionPreference='Stop'
if($env:OS -ne 'Windows_NT'){throw 'Native Windows required'}
New-Item -ItemType Directory -Path $Evidence -Force | Out-Null
$Evidence=(Resolve-Path -LiteralPath $Evidence).Path
function Probe-Native([string]$exe,[string[]]$argv){
 $previous=$ErrorActionPreference
 try{
  $ErrorActionPreference='Continue'
  $global:LASTEXITCODE=$null
  $lines=@(& $exe @argv 2>&1)
  $code=$LASTEXITCODE
  return [pscustomobject]@{Exit=$code;Text=($lines | ForEach-Object {$_.ToString()}) -join "`n"}
 }finally{$ErrorActionPreference=$previous}
}
try{
 $paths=@()
 if($Python){$paths+= $Python}else{
  # Prefer the actual conventional runtime, not the generic WindowsApps shortcut.
  $paths+="$env:LOCALAPPDATA\Programs\Python\Python313\python.exe"
  foreach($base in @('HKCU:\Software\Python','HKLM:\Software\Python','HKLM:\Software\WOW6432Node\Python')){
   foreach($company in @(Get-ChildItem -LiteralPath $base -ErrorAction SilentlyContinue)){
    foreach($tag in @(Get-ChildItem -LiteralPath $company.PSPath -ErrorAction SilentlyContinue)){
     $key=Join-Path $tag.PSPath 'InstallPath'
     if(Test-Path -LiteralPath $key){
      $item=Get-Item -LiteralPath $key
      $exe=$item.GetValue('ExecutablePath'); $dir=$item.GetValue('')
      if($exe){$paths+=[string]$exe}; if($dir){$paths+=Join-Path ([string]$dir) 'python.exe'}
     }
    }
   }
  }
  foreach($root in @("$env:LOCALAPPDATA\Programs\Python","$env:LOCALAPPDATA\Python",$env:ProgramFiles,${env:ProgramFiles(x86)})){
   if($root -and (Test-Path -LiteralPath $root)){
    foreach($dir in @(Get-ChildItem -LiteralPath $root -Directory -ErrorAction SilentlyContinue | Where-Object {$_.Name -like 'Python*'})){$paths+=Join-Path $dir.FullName 'python.exe'}
   }
  }
  foreach($name in @('python.exe','python3.exe')){
   $paths+=@(Get-Command $name -All -CommandType Application -ErrorAction SilentlyContinue | ForEach-Object {$_.Source})
  }
  # Launcher/manager listing only. Never invoke a launcher to auto-install a runtime.
  foreach($name in @('pymanager.exe','py.exe')){
   foreach($cmd in @(Get-Command $name -All -CommandType Application -ErrorAction SilentlyContinue)){
    $argv=if($name -eq 'pymanager.exe'){@('list','--format=exe')}else{@('-0p')}
    $r=Probe-Native $cmd.Source $argv
    Add-Content -LiteralPath (Join-Path $Evidence 'python-discovery.log') -Value "$name listing exit=$($r.Exit)`n$($r.Text)"
    if($r.Exit -eq 0){foreach($line in ($r.Text -split '\r?\n')){if($line -match '(?i)([A-Z]:\\.+?python(?:[0-9.]*)?\.exe)\s*"?\s*$'){$paths+=$Matches[1]}}}
   }
  }
 }
 $actual=$null
 foreach($candidate in @($paths | Where-Object {$_} | Select-Object -Unique)){
  if(!(Test-Path -LiteralPath $candidate -PathType Leaf)){continue}
  $candidate=(Resolve-Path -LiteralPath $candidate).Path
  if((Split-Path -Parent $candidate) -eq (Join-Path $env:LOCALAPPDATA 'Microsoft\WindowsApps')){continue}
  $r=Probe-Native $candidate @('-I','-c','import sys, csv, hashlib, json, zipfile, pathlib, subprocess, argparse, re, base64, urllib.parse; print(sys.executable); sys.exit(0 if sys.version_info >= (3,11) else 3)')
  Add-Content -LiteralPath (Join-Path $Evidence 'python-discovery.log') -Value "$candidate exit=$($r.Exit)`n$($r.Text)"
  if($r.Exit -eq 0 -and (Test-Path -LiteralPath $r.Text.Trim() -PathType Leaf)){$actual=(Resolve-Path -LiteralPath $r.Text.Trim()).Path;break}
 }
 if(!$actual){throw 'No functioning Python >=3.11 runtime identified. Supply -Python with the verified full executable path.'}
 Write-Host "Using Python: $actual"
 $ReferenceRoot=(Resolve-Path -LiteralPath $ReferenceRoot).Path
 $SdkArchive=(Resolve-Path -LiteralPath $SdkArchive).Path
 $workroot=(Resolve-Path -LiteralPath "$HOME\source\repos").Path
 $old="$HOME\source\repos\VR-Release\Work-20261201-135848-515\VisualReports\artifacts\installer\output\VisualReports-Private-Setup-win-x64.exe"
 # Same directory layout in reviewed source and the external APPLY kit's Preflight folder.
 $helper=Join-Path $PSScriptRoot '..\tools\check_release_prerequisites.py'
 $argsList=@('-I',$helper,'--sdk',$SdkArchive,'--references',$ReferenceRoot,'--workroot',$workroot,'--evidence',$Evidence,'--historical',$old)
 if($ISCC){$argsList+=@('--iscc',$ISCC)}
 Write-Host 'Checking SDK/reference hashes, capacity and native Inno engine (no installer output)'
 $r=Probe-Native $actual $argsList
 $r.Text | Set-Content -LiteralPath (Join-Path $Evidence 'local-prerequisites.log') -Encoding UTF8
 if($r.Exit -ne 0){Write-Host $r.Text;throw "Local release preflight failed; inspect $Evidence"}
 $result=Get-Content -Raw -LiteralPath (Join-Path $Evidence 'local-prerequisites.json') | ConvertFrom-Json
 if($result.Status -ne 'LOCAL_PREREQUISITES_PASS'){throw 'Local preflight evidence incomplete'}
 # Reuse the already-proven Windows PowerShell service-index probe. Not a vulnerability audit.
 $network=@()
 foreach($uri in @('https://api.nuget.org/v3/index.json','https://data.nuget.org/v3/index.json')){
  $index=Invoke-RestMethod -Uri $uri -TimeoutSec 20
  $resources=@($index.resources | Where-Object {$_})
  if(!$resources.Count){throw "Empty NuGet service index: $uri"}
  if($uri -match 'data\.nuget\.org' -and (@($resources | Where-Object {$_.'@type' -match 'VulnerabilityInfo'}).Count -eq 0)){throw 'NuGet security index missing VulnerabilityInfo'}
  $network+= [pscustomobject]@{URI=$uri;Resources=$resources.Count}
 }
 $network | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Evidence 'nuget-connectivity.json') -Encoding UTF8
 'PREFLIGHT_PASS' | Set-Content -LiteralPath (Join-Path $Evidence 'status.txt')
 Write-Host "PREFLIGHT_PASS: Python $($result.Python.Version); Inno Setup $($result.Compiler.Version)" -ForegroundColor Green
 return $result
}catch{
 $_ | Out-String | Set-Content -LiteralPath (Join-Path $Evidence 'failure.txt') -Encoding UTF8
 'BLOCKED_OR_FAIL' | Set-Content -LiteralPath (Join-Path $Evidence 'status.txt')
 throw
}
