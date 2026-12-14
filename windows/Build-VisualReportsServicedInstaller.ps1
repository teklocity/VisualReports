# PRIVATE - build a reviewed Git commit in an isolated workspace; no remote operations, install or signing.
[CmdletBinding()]
param(
 [Parameter(Mandatory=$true)][string]$ReferenceRoot,
 [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-fA-F]{40}$')][string]$ExpectedTree,
 [string]$SdkArchive = "$HOME\Downloads\dotnet-sdk-10.0.405-win-x64-recovery.zip",
 [string]$ISCC = ""
)
$ErrorActionPreference='Stop'
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$work=Join-Path $HOME "source\repos\VR-Serviced-Build-$stamp"
$results=Join-Path $work 'Evidence'
$source=Join-Path $work 'VisualReports'
New-Item -ItemType Directory -Path $work,$results | Out-Null
$commit=$null; $tree=$null; $sdk=$null; $installerBuilt=$false; $state='BLOCKED_OR_FAIL'; $failure=$null; $entered=$false
$envNames=@('DOTNET_ROOT','PATH','DOTNET_CLI_HOME','DOTNET_CLI_TELEMETRY_OPTOUT','NUGET_PACKAGES','NUGET_CERT_REVOCATION_MODE','Platform')
$saved=@{}; foreach($n in $envNames){$saved[$n]=[Environment]::GetEnvironmentVariable($n,'Process')}
function Assert-Hash($file,$expected,$algorithm='SHA256') {
 if (!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-FileHash -LiteralPath $file -Algorithm $algorithm).Hash -ne $expected){throw "Missing or changed input: $file"}
}
function Run-Logged([string]$name,[string]$exe,[string[]]$arguments) {
 Write-Host "Running $name" -ForegroundColor Cyan
 $log=Join-Path $results "$name.log"
 $ErrorActionPreference='Continue'
 try { & $exe @arguments *> $log; $code=$LASTEXITCODE } finally { $ErrorActionPreference='Stop' }
 Set-Content -LiteralPath (Join-Path $results "$name.exit.txt") -Value $code
 Get-Content -LiteralPath $log -Tail 5 | Write-Host
 if($code -ne 0){throw "$name failed ($code): $log"}
 if(Select-String -LiteralPath $log -Pattern '\bNU190[0-5]\b|\bNU30[0-9][0-9]\b' -Quiet){throw "$name contains audit/signature diagnostics: $log"}
}
function Verify-Source {
 foreach($row in $manifest){Assert-Hash (Join-Path $work $row.File) $row.SHA256}
}
try {
 if($env:OS -ne 'Windows_NT'){throw 'Native Windows required.'}
 $repo=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
 $ReferenceRoot=(Resolve-Path -LiteralPath $ReferenceRoot).Path
 $SdkArchive=(Resolve-Path -LiteralPath $SdkArchive).Path
 $git=(Get-Command git.exe -ErrorAction Stop).Source
 $py=(Get-Command python.exe -ErrorAction Stop).Source
 Run-Logged 'python-version' $py @('-c','import sys; assert sys.version_info >= (3,11), sys.version; print(sys.version)')
 $commit=(& $git -C $repo rev-parse HEAD); if($LASTEXITCODE -ne 0){throw 'Cannot resolve committed source'}
 $tree=(& $git -C $repo rev-parse 'HEAD^{tree}'); if($LASTEXITCODE -ne 0 -or $tree -ne $ExpectedTree){throw "Reviewed source tree mismatch: $tree"}
 & $git -C $repo merge-base --is-ancestor b5dab75431cfa791d7bc61e70785c14863a0a4cb $commit
 if($LASTEXITCODE -ne 0){throw 'Commit is not descended from the December 10 qualified source'}
 $dirty=@(& $git -C $repo status --porcelain --untracked-files=no); if($LASTEXITCODE -ne 0 -or $dirty.Count){throw 'Tracked worktree/index must be clean'}
 [ordered]@{Commit=$commit;Tree=$tree;QualifiedParent='b5dab75431cfa791d7bc61e70785c14863a0a4cb';ReferenceRoot=$ReferenceRoot} | ConvertTo-Json | Set-Content (Join-Path $results 'source-identity.json') -Encoding UTF8
 # Prefer the previously qualified compiler; never silently switch major/toolchain versions.
 $explicitCompiler = ![string]::IsNullOrWhiteSpace($ISCC)
 if($explicitCompiler){
  if(!(Test-Path -LiteralPath $ISCC -PathType Leaf)){throw "Specified ISCC not found: $ISCC"}
  $ISCC=(Resolve-Path -LiteralPath $ISCC).Path
 }else{
  $roots=@($env:LOCALAPPDATA,$env:ProgramFiles,${env:ProgramFiles(x86)},$env:ProgramW6432) | Where-Object {$_}
  $candidates=@()
  if($env:LOCALAPPDATA){$candidates+=Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'}
  foreach($root in $roots){$candidates+=Join-Path $root 'Inno Setup 6\ISCC.exe'}
  $candidates+=@(Get-Command ISCC.exe -CommandType Application -All -ErrorAction SilentlyContinue | ForEach-Object {$_.Source})
  $ISCC=$null
  foreach($candidate in ($candidates | Select-Object -Unique)){
   if(Test-Path -LiteralPath $candidate -PathType Leaf){
    $v=(Get-Item -LiteralPath $candidate).VersionInfo
    if($v.FileMajorPart -eq 6 -and $v.FileMinorPart -eq 7 -and $v.FileBuildPart -eq 3){$ISCC=(Resolve-Path -LiteralPath $candidate).Path; break}
   }
  }
  if(!$ISCC){throw 'Previously qualified Inno Setup 6.7.3 compiler not found; supply -ISCC with a full path to a supported Inno Setup 6.3+ (6.x) or 7.x compiler to choose it explicitly.'}
 }
 $iv=(Get-Item -LiteralPath $ISCC).VersionInfo
 if((Split-Path -Leaf $ISCC) -ne 'ISCC.exe' -or !(($iv.FileMajorPart -eq 6 -and $iv.FileMinorPart -ge 3) -or $iv.FileMajorPart -eq 7)){
  throw "Unsupported Inno compiler: $ISCC ($($iv.FileVersion)); expected Inno Setup 6.3+ (6.x) or 7.x."
 }
 $compilerHash=(Get-FileHash -LiteralPath $ISCC -Algorithm SHA256).Hash
 $iv | Format-List * | Out-File (Join-Path $results 'inno-version.txt')
 Get-FileHash -LiteralPath $ISCC -Algorithm SHA256 | Format-List | Out-File (Join-Path $results 'inno-hash.txt')
 [ordered]@{Path=$ISCC;Version=$iv.FileVersion;SHA256=$compilerHash;ExplicitSelection=$explicitCompiler;HistoricalVersion='6.7.3'} | ConvertTo-Json | Set-Content (Join-Path $results 'inno-selection.json') -Encoding UTF8
 Write-Host "Selected Inno Setup compiler: $ISCC ($($iv.FileVersion))" -ForegroundColor Cyan
 # Archive only committed bytes; verify every Git blob and the full inventory before extracting.
 $snapshot=Join-Path $work 'Source.zip'
 Run-Logged 'git-snapshot' $git @('-C',$repo,'archive','--format=zip','--prefix=VisualReports/',"--output=$snapshot",$commit)
 Run-Logged 'snapshot-verification' $py @((Join-Path $repo 'tools/verify_release_snapshot.py'),$repo,$commit,$snapshot,$work,(Join-Path $results 'Source-Manifest.csv'))
 $manifest=@(Import-Csv (Join-Path $results 'Source-Manifest.csv')); if(!$manifest.Count){throw 'Empty committed source manifest'}
 Verify-Source
 "PASS $($manifest.Count) committed source files" | Set-Content (Join-Path $results 'source-before.txt')
 Get-FileHash -LiteralPath $snapshot -Algorithm SHA256 | Format-List | Out-File (Join-Path $results 'source-archive-hash.txt')
 $inputRoot=Join-Path $results 'ReferenceInputs'
 New-Item -ItemType Directory -Path $inputRoot | Out-Null
 foreach($relative in @(
  'Hosted/VisualReports.Designer.Avalonia-net10.0-win-x64.cdx.json',
  'Hosted/VisualReports.Designer.Avalonia-net10.0.cdx.json',
  'Hosted/VisualReports.Example.PrintPreview-net10.0-win-x64.cdx.json',
  'Hosted/VisualReports.Example.PrintPreview-net10.0.cdx.json',
  'Hosted/windows-payload-preflight.json',
  'Supplier-SDK-Legal/LICENSE.txt',
  'Supplier-SDK-Legal/ThirdPartyNotices.txt',
  'Expected-Packages.csv'
 )){
  $dest=Join-Path $inputRoot $relative
  New-Item -ItemType Directory -Path (Split-Path $dest -Parent) -Force | Out-Null
  Copy-Item -LiteralPath (Join-Path $ReferenceRoot $relative) -Destination $dest
 }
 $ReferenceRoot=$inputRoot
 Assert-Hash (Join-Path $ReferenceRoot 'Hosted/VisualReports.Designer.Avalonia-net10.0-win-x64.cdx.json') '8f4779fd3d38bed5563455bb7f34cebc88ad7c3aad511f198627a547a7169bd5'
 Assert-Hash (Join-Path $ReferenceRoot 'Hosted/VisualReports.Designer.Avalonia-net10.0.cdx.json') '531ac38ebaddf4ace73bddfa5a66c977d9eba056d3f0717ad8a484f1f6facf44'
 Assert-Hash (Join-Path $ReferenceRoot 'Hosted/VisualReports.Example.PrintPreview-net10.0-win-x64.cdx.json') '5bd95ffc4d73a628ba15d404178d70d4f4322921d2f1583f419a7480964037c9'
 Assert-Hash (Join-Path $ReferenceRoot 'Hosted/VisualReports.Example.PrintPreview-net10.0.cdx.json') '80ed581a295df41b3fbd2f2864faefe8f8ee09143e74b2e8513a0fcc425b9997'
 Assert-Hash (Join-Path $ReferenceRoot 'Hosted/windows-payload-preflight.json') '137a8c4b262b4a1684ddf35737f034c04383437599eb369d46d1aa1aea4f2c43'
 Assert-Hash (Join-Path $ReferenceRoot 'Supplier-SDK-Legal/LICENSE.txt') '7f6839a61ce892b79c6549e2dc5a81fdbd240a0b260f8881216b45b7fda8b45d'
 Assert-Hash (Join-Path $ReferenceRoot 'Supplier-SDK-Legal/ThirdPartyNotices.txt') '387f2a4d457d0885d65589c117dab1bb9f36f2b8e0dfdcf807855078b05f5450'
 Assert-Hash (Join-Path $ReferenceRoot 'Expected-Packages.csv') '1e7a625e13e4200d3402d933a46c0118fec5eb8ff090e9d7cc4bdb070efad56c'
 Assert-Hash $SdkArchive '0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282' SHA512
 # Extract the already verified local SDK archive into the fresh isolated workspace; no download.
 $sdk=Join-Path $work 'SDK'; Write-Host 'Extracting verified local SDK (no download)' -ForegroundColor Cyan
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 [IO.Compression.ZipFile]::ExtractToDirectory($SdkArchive,$sdk)
 $dotnet=Join-Path $sdk 'dotnet.exe'
 $old="$HOME\source\repos\VR-Release\Work-20261201-135848-515\VisualReports\artifacts\installer\output\VisualReports-Private-Setup-win-x64.exe"
 if(Test-Path -LiteralPath $old){Assert-Hash $old '96D4C568F94FDA7BE2A3E6049FD4790F174C634E2D31C741EF1AF915551BD182'; 'PASS original installer hash' | Set-Content (Join-Path $results 'historical-installer.txt')}else{'Original installer not accessible at recorded location; untouched' | Set-Content (Join-Path $results 'historical-installer.txt')}
 $env:DOTNET_ROOT=$sdk; $env:PATH="$sdk;$($saved['PATH'])"; $env:DOTNET_CLI_HOME=Join-Path $work 'cli-home'; $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'; $env:NUGET_PACKAGES=Join-Path $work 'packages'; $env:NUGET_CERT_REVOCATION_MODE='online'; Remove-Item Env:Platform -ErrorAction SilentlyContinue
 Push-Location $source; $entered=$true
 $version=(& $dotnet --version | Select-Object -Last 1).Trim(); if($LASTEXITCODE -ne 0 -or $version -ne '10.0.405'){throw "Unexpected SDK $version"}
 Run-Logged 'sdk-info' $dotnet @('--info')
 # Reuse the established audit, not the obsolete full release wrapper. Child process isolates exit handling.
 Run-Logged 'online-audit' 'powershell.exe' @('-NoProfile','-File',(Join-Path $source 'windows\Run-Online-Dependency-Audit.ps1'))
 $audit=@(Get-ChildItem (Join-Path $source 'artifacts\qa') -Directory -Filter 'online-nuget-audit-*'); if($audit.Count -ne 1){throw 'Expected one current audit result directory'}
 Copy-Item -LiteralPath $audit[0].FullName -Destination (Join-Path $results 'OnlineAudit') -Recurse
 $auditResult=Get-Content -Raw (Join-Path $audit[0].FullName 'audit-result.json') | ConvertFrom-Json
 if($auditResult.status -ne 'PASS' -or @($auditResult.targets).Count -ne 5){throw 'Online audit did not pass all five scopes'}
 $expected=@(Import-Csv (Join-Path $ReferenceRoot 'Expected-Packages.csv'))
 $targets=@(@{Name='Designer';Project='src\VisualReports.Designer.Avalonia\VisualReports.Designer.Avalonia.csproj';Assembly='VisualReports.Designer.Avalonia'},@{Name='Dashboard';Project='samples\PrintPreview\VisualReports.Example.PrintPreview.csproj';Assembly='VisualReports.Example.PrintPreview'})
 foreach($t in $targets){
  $name=$t.Name; $project=$t.Project; $dir=Join-Path $source "artifacts\installer\publish\$name"
  # Audit already restored both shipping RID projects. No duplicate restore.
  Run-Logged "$name-publish" $dotnet @('publish',$project,'-c','Release','-r','win-x64','--self-contained','true','--no-restore','-p:PublishTrimmed=false','-p:PublishSingleFile=false','-p:DebugType=None','-p:DebugSymbols=false','--warnaserror','-o',$dir)
  if($name -eq 'Dashboard' -and (Test-Path -LiteralPath (Join-Path $dir 'northwind.json'))){Remove-Item -LiteralPath (Join-Path $dir 'northwind.json')}
  $assets=Join-Path (Split-Path $project -Parent) 'obj\project.assets.json'
  Copy-Item -LiteralPath $assets -Destination (Join-Path $results "$name-assets.json")
  $graph=Get-Content -Raw -LiteralPath $assets | ConvertFrom-Json
  foreach($lib in @($graph.libraries.PSObject.Properties | Where-Object {$_.Value.type -eq 'package'})){
   $parts=$lib.Name -split '/',2; $row=@($expected | Where-Object {$_.package_id -eq $parts[0] -and $_.version -eq $parts[1]}); if($row.Count -ne 1){throw "Unexpected package in $name : $($lib.Name)"}
   $archive=Join-Path (Join-Path $env:NUGET_PACKAGES $lib.Value.path) ($parts[0].ToLowerInvariant()+'.'+$parts[1]+'.nupkg'); Assert-Hash $archive $row[0].sha256
  }
  foreach($suffix in @('deps.json','runtimeconfig.json')){Copy-Item -LiteralPath (Join-Path $dir ($t.Assembly+'.'+$suffix)) -Destination (Join-Path $results "$name-$suffix")}
  Run-Logged "$name-data" $py @('tools/verify_public_data_payload.py',$dir)
  Run-Logged "$name-sbom" $py @('tools/generate_nuget_sbom.py',$assets,(Join-Path $results 'SBOM'))
 }
 # Pin the three resolved runtime archives to returned supplier bytes.
 foreach($row in @($expected | Where-Object {$_.package_id -like 'microsoft.*.app.runtime.win-x64'})){
  $id=$row.package_id.ToLowerInvariant(); $archive=Join-Path $env:NUGET_PACKAGES "$id\10.0.16\$id.10.0.16.nupkg"; Assert-Hash $archive $row.sha256
 }
 $expected | Export-Csv (Join-Path $results 'Expected-Packages.csv') -NoTypeInformation
 Run-Logged 'source-distribution' $py @('tools/verify_distribution_source.py')
 Run-Logged 'release-sample-assets' $py @('tools/verify_release_sample_assets.py')
 Run-Logged 'vendor-notices' $py @('tools/check_vendor_notices.py')
 Run-Logged 'windows-payload' $py @('tools/verify_windows_payload.py','--runtime-version','10.0.16','--output',(Join-Path $results 'windows-payload-preflight.json'))
 # Reconcile exact package bytes, current vs hosted graph, all matching supplier runtime files,
 # and stage original supplier legal text under each application's recursive installer payload.
 Run-Logged 'complete-payload' $py @((Join-Path $source 'tools/complete_installer_payload.py'),$source,$results,$ReferenceRoot,$env:NUGET_PACKAGES,$SdkArchive)
 foreach($app in @('Designer','Dashboard')){Copy-Item -LiteralPath (Join-Path $source "artifacts\installer\publish\$app\Runtime-Legal") -Destination (Join-Path $results "$app-Runtime-Legal") -Recurse}
 Verify-Source; "PASS $($manifest.Count) committed source files" | Set-Content (Join-Path $results 'source-after.txt')
 $outdir=Join-Path $source 'artifacts\installer\output'; New-Item -ItemType Directory -Path $outdir | Out-Null
 $setup=Join-Path $outdir 'VisualReports-Private-Setup-win-x64.exe'
 if(Test-Path -LiteralPath $setup){throw 'Unexpected existing installer in fresh workspace'}
 Assert-Hash $ISCC $compilerHash
 Run-Logged 'compile-installer' $ISCC @((Join-Path $source 'installer\VisualReports.iss'))
 if(!(Test-Path -LiteralPath $setup -PathType Leaf) -or (Get-Item -LiteralPath $setup).Length -le 0){throw 'No installer generated'}
 Assert-Hash $ISCC $compilerHash
 $installerBuilt=$true
 [ordered]@{Path=$setup;Bytes=(Get-Item -LiteralPath $setup).Length;SHA256=(Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash;Signature=(Get-AuthenticodeSignature -LiteralPath $setup).Status.ToString()} | ConvertTo-Json | Set-Content (Join-Path $results 'installer.json')
 if(Test-Path -LiteralPath $old){Assert-Hash $old '96D4C568F94FDA7BE2A3E6049FD4790F174C634E2D31C741EF1AF915551BD182'}
 Verify-Source; "PASS $($manifest.Count) committed source files after compiler" | Set-Content (Join-Path $results 'source-after.txt')
 $state='PRIVATE_INSTALLER_BUILT_PENDING_NATIVE_ACCEPTANCE'

}catch{$failure=$_.Exception.Message; Write-Host "BLOCKED: $failure" -ForegroundColor Red; $_ | Out-String | Set-Content (Join-Path $results 'failure.txt')}
finally{
 if($entered){Pop-Location}
 foreach($n in $envNames){[Environment]::SetEnvironmentVariable($n,$saved[$n],'Process')}
 # Retain the audit directory even if the audit itself failed.
 $auditFolder=Join-Path $source 'artifacts\qa'
 if((Test-Path -LiteralPath $auditFolder) -and !(Test-Path -LiteralPath (Join-Path $results 'OnlineAudit'))){foreach($a in @(Get-ChildItem -LiteralPath $auditFolder -Directory -Filter 'online-nuget-audit-*')){Copy-Item -LiteralPath $a.FullName -Destination $results -Recurse}}
 [ordered]@{Status=$state;Failure=$failure;Workspace=$work;Source=$source;SdkRoot=$sdk;InstallerBuilt=$installerBuilt;Commit=$commit;Tree=$tree;PublicReleaseApproved=$false} | ConvertTo-Json | Set-Content (Join-Path $results 'status.json') -Encoding UTF8
 $out=Join-Path "$HOME\Downloads" "VisualReports-V9-Serviced-Build-Evidence-$stamp.zip"
 Compress-Archive -Path (Join-Path $results '*') -DestinationPath $out
 Write-Host "Evidence ZIP: $out"; Write-Host "Status: $state"; Write-Host "Retain workspace: $work"
}
if($state -ne 'PRIVATE_INSTALLER_BUILT_PENDING_NATIVE_ACCEPTANCE'){exit 1}
