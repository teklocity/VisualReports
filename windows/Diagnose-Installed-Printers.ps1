# Read-only diagnostic. Run as same Windows user who launches Visual Reports.
param([string]$OutputDirectory = '')
$ErrorActionPreference = 'Continue'
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path (Get-Location).Path ('artifacts\qa\printer-discovery-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
}
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$path = Join-Path $OutputDirectory 'windows-printers.txt'
@('Visual Reports: installed printer discovery',('Date: '+(Get-Date -Format o)),('User: '+[Environment]::UserName),'') | Out-File $path -Encoding utf8
try {
    'Get-Printer:' | Out-File $path -Append
    Get-Printer | Select Name,Type,DriverName,PortName,PrinterStatus | Format-Table -AutoSize | Out-String | Out-File $path -Append
} catch { ('Get-Printer failed: '+$_.Exception.Message) | Out-File $path -Append }
try {
    'Win32_Printer:' | Out-File $path -Append
    Get-CimInstance Win32_Printer | Select Name,Default,Network,WorkOffline,PortName | Format-Table -AutoSize | Out-String | Out-File $path -Append
} catch { ('Win32_Printer failed: '+$_.Exception.Message) | Out-File $path -Append }
try { ('Spooler: ' + (Get-Service Spooler).Status) | Out-File $path -Append }
catch { ('Spooler unavailable: '+$_.Exception.Message) | Out-File $path -Append }
Write-Host "Printer inventory saved: $path"
Write-Host 'Review printer names before sharing, if they are private.'
