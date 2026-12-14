# Read-only installed binary/attribution verification. Run after a fresh install on a disposable test machine.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$InstalledRoot,
      [Parameter(Mandatory=$true)][string]$SourceRoot,
      [Parameter(Mandatory=$true)][string]$BuildResults)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $InstalledRoot).Path
$source=(Resolve-Path -LiteralPath $SourceRoot).Path
$results=(Resolve-Path -LiteralPath $BuildResults).Path
$rows=@()
function Check-File([string]$Path,[string]$Hash){
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)){throw "Missing: $Path"}
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Hash){throw "Hash mismatch: $Path"}
    return [pscustomobject]@{File=$Path;Hash=$Hash;Status='PASS'}
}
foreach($app in @('Designer','Dashboard')){
    $dir=Join-Path $root $app
    $expected=@(Import-Csv (Join-Path $results "$app-payload.csv"))
    if (!$expected.Count){throw "Empty staged manifest: $app"}
    $actual=@(Get-ChildItem -LiteralPath $dir -Recurse -File | ForEach-Object {$_.FullName.Substring($dir.Length+1)})
    if (@(Compare-Object ($expected.File | Sort-Object) ($actual | Sort-Object)).Count -ne 0){throw "Missing or extra installed files in $app"}
    foreach($r in $expected){$rows+=Check-File (Join-Path $dir $r.File) $r.Hash}
}
$legal=@{'LICENSE'='LICENSE';'NOTICE'='NOTICE';'Legal/ANGLE-LICENSE.txt'='third_party/licenses/ANGLE-LICENSE.txt';'Legal/MIT-LICENSE.txt'='third_party/licenses/MIT-LICENSE.txt';'Legal/THIRD-PARTY-NOTICES.md'='third_party/THIRD-PARTY-NOTICES.md';'Legal/NORTHWIND-NOTICE.md'='third_party/NORTHWIND-NOTICE.md';'Legal/NORTHWIND-LEGACY-PORTRAITS-NOTICE.md'='third_party/NORTHWIND-LEGACY-PORTRAITS-NOTICE.md';'Legal/OSS-NUGET-DEPENDENCY-INVENTORY-20261110.csv'='engineering/OSS-NUGET-DEPENDENCY-INVENTORY-20261110.csv'}
$legal['Legal/vendor-inventory.json']='third_party/licenses/vendor-inventory.json'
$legal['Legal/VENDOR-NOTICE-SUPPLEMENT.md']='third_party/VENDOR-NOTICE-SUPPLEMENT.md'
foreach($file in @(Get-ChildItem -LiteralPath (Join-Path $source 'third_party/licenses/vendor') -File)){$legal['Legal/Vendor/'+$file.Name]='third_party/licenses/vendor/'+$file.Name}
foreach($f in $legal.Keys){$hash=(Get-FileHash -LiteralPath (Join-Path $source $legal[$f]) -Algorithm SHA256).Hash;$rows+=Check-File (Join-Path $root $f) $hash}
# New serviced builds additionally supply a complete legal payload inventory. Old
# evidence without this manifest retains its historical verification scope.
$legalManifest=Join-Path $results 'legal-payload.csv'
if(Test-Path -LiteralPath $legalManifest -PathType Leaf){
    $expectedLegal=@(Import-Csv -LiteralPath $legalManifest)
    if(!$expectedLegal.Count -or @($expectedLegal.File | Sort-Object -Unique).Count -ne $expectedLegal.Count){throw 'Empty or duplicate legal payload manifest'}
    if(@(Compare-Object ($legal.Keys | Sort-Object) ($expectedLegal.File | Sort-Object)).Count -ne 0){throw 'Staged legal manifest differs from source mapping'}
    foreach($r in $expectedLegal){
        if((Get-FileHash -LiteralPath (Join-Path $source $legal[$r.File]) -Algorithm SHA256).Hash -ne $r.Hash){throw "Staged legal hash differs from source: $($r.File)"}
    }
    $actualLegal=@(Get-ChildItem -LiteralPath (Join-Path $root 'Legal') -File -Recurse -Force | ForEach-Object {$_.FullName.Substring($root.Length+1).Replace('\','/')})
    $expectedLegalPaths=@($expectedLegal.File | Where-Object {$_ -like 'Legal/*'})
    if(@(Compare-Object ($expectedLegalPaths | Sort-Object) ($actualLegal | Sort-Object)).Count -ne 0){throw 'Missing or extra installed Legal files'}
}
# Data/attribution bytes already covered by the complete per-app staged file manifests above.
# Do not assume a shared public-data-payload.csv exists in every qualification kit.
$rows | Export-Csv (Join-Path $results 'installed-file-verification.csv') -NoTypeInformation
Write-Host "PASS: $($rows.Count) installed hash checks; no install/repair/uninstall or legal approval inferred."
