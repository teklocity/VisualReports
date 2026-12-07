# Windows owner action — isolated official dependency restore only
Private SDK preview.2, November 25, 2026. No GUI, printer, production or publication action.

Use File Explorer to extract the original `VisualReports-SDK-PREVIEW2-Focused-Windows-Qualification-Kit-20261125(1).zip` to a NEW folder, not the accepted v1.0 repository. Open the folder containing `NuGet.Config`, `PrivateFeed`, and `ConsumerAvalonia`. Open PowerShell there. The following commands are a proposed Windows-only procedure, not executed in Linux. It makes a unique new package cache, keeps existing locks unchanged, collects restore output and inventory, and prepares a single ZIP for return. Do not run the consumer or WinForms pack yet. Stop if prerequisite paths or .NET 10 SDK are absent.

```powershell
$project = '.\ConsumerAvalonia\VisualReports.Example.NuGetAvaloniaPreview.csproj'
$lock = '.\ConsumerAvalonia\packages.lock.json'
if (!(Test-Path $project) -or !(Test-Path $lock) -or !(Test-Path '.\NuGet.Config')) { throw 'Open PowerShell in the extracted kit root.' }
if (@(Get-ChildItem .\PrivateFeed -Filter '*.nupkg').Count -ne 7) { throw 'Expected seven original private packages.' }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$evidence = Join-Path (Get-Location) "V7-Dependency-Results-$stamp"
$cache = Join-Path $evidence 'FreshCache'
New-Item -ItemType Directory -Path $cache -Force | Out-Null
$version = (& dotnet --version).Trim()
if ($LASTEXITCODE -ne 0 -or $version -notmatch '^10\.') { throw '.NET 10 SDK required.' }
$version | Set-Content (Join-Path $evidence 'dotnet-version.txt')
$before = (Get-FileHash $lock -Algorithm SHA256).Hash
$before | Set-Content (Join-Path $evidence 'lock-before.txt')
Copy-Item .\NuGet.Config (Join-Path $evidence 'original-NuGet.Config')
# Explicit source mapping: TEKlocity only from included private feed; third parties only from official HTTPS.
$config = Join-Path (Get-Location) "V7-Official-$stamp.Config"
@'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources><clear /><add key="VisualReportsPrivate" value="PrivateFeed" /><add key="NuGetOrg" value="https://api.nuget.org/v3/index.json" /></packageSources>
  <packageSourceMapping><packageSource key="VisualReportsPrivate"><package pattern="TEKlocity.VisualReports.*" /></packageSource><packageSource key="NuGetOrg"><package pattern="*" /></packageSource></packageSourceMapping>
  <auditSources><clear /><add key="NuGetSecurity" value="https://data.nuget.org/v3/index.json" /></auditSources>
</configuration>
'@ | Set-Content -LiteralPath $config -Encoding UTF8
Copy-Item $config (Join-Path $evidence 'used-NuGet.Config')
& dotnet restore $project --configfile $config --locked-mode --packages $cache --no-http-cache -p:NuGetAudit=true -p:NuGetAuditMode=all -p:NuGetAuditLevel=low --verbosity normal *> (Join-Path $evidence 'restore.log')
$restoreExit = $LASTEXITCODE
$restoreExit | Set-Content (Join-Path $evidence 'restore-exit.txt')
$after = (Get-FileHash $lock -Algorithm SHA256).Hash
$after | Set-Content (Join-Path $evidence 'lock-after.txt')
Get-Content (Join-Path $evidence 'restore.log') -Tail 25
$warnings = @(Select-String -Path (Join-Path $evidence 'restore.log') -Pattern '\bNU190[0-5]\b')
if ($warnings.Count -gt 0) { $warnings.Line | Set-Content (Join-Path $evidence 'audit-warnings.txt') }
$status = if ($restoreExit -ne 0 -or $before -ne $after -or $warnings.Count -gt 0) { 'BLOCKED_OR_FAIL' } else { 'RESTORE_COMPLETED_PENDING_REVIEW' }
$status | Set-Content (Join-Path $evidence 'status.txt')
# Collect only package archives from the isolated cache, not expanded native DLLs.
$archives = Join-Path $evidence 'PackageArchives'
New-Item -ItemType Directory -Path $archives -Force | Out-Null
Get-ChildItem $cache -Recurse -File -Filter '*.nupkg' | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $archives }
Get-ChildItem $archives -File | Get-FileHash -Algorithm SHA256 | Select-Object @{Name='File';Expression={Split-Path $_.Path -Leaf}}, Hash | Export-Csv (Join-Path $evidence 'package-sha256.csv') -NoTypeInformation
# PackageArchives plus logs/config/status only; excludes expanded FreshCache.
$zip = "$evidence.zip"
$items = @(Get-ChildItem -LiteralPath $evidence | Where-Object { $_.Name -ne 'FreshCache' } | ForEach-Object { $_.FullName })
Compress-Archive -Path $items -DestinationPath $zip
Write-Host "Return this ZIP: $zip"
Write-Host "Status: $status; restore exit: $restoreExit; lock unchanged: $($before -eq $after)"
```

Upload the one `V7-Dependency-Results-*.zip` even if restore fails. The archive may be several hundred MB when successful; this supplies actual official package bytes for sandbox use. If file size prevents upload, return the log/config/status/hash files first and report the size. Do not edit the lock file, substitute historical packages or disregard audit warnings. The command does not by itself qualify the SDK supply chain or all consumer graphs; results require review. The restore recipe is untested on Windows in this increment.
