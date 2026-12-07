<#
.SYNOPSIS
    Read native Windows monitor DPI without launching Visual Reports.
.DESCRIPTION
    Qualification-only independent Windows baseline. Does not alter display settings,
    application DPI settings, production source, or installed applications.
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -eq 'Core' -and -not $IsWindows) {
    throw 'Windows monitor DPI preflight must run in an interactive Windows desktop session.'
}
if (-not ('VisualReports.Qualification.MonitorDpiProbe' -as [type])) {
    Add-Type -Path (Join-Path $PSScriptRoot 'MonitorDpiProbe.cs') -ErrorAction Stop
}
@([VisualReports.Qualification.MonitorDpiProbe]::ReadAll() | ForEach-Object {
    [pscustomobject]@{
        Monitor = $_.Name
        Position = $_.Position
        EffectiveDpiX = [int]$_.EffectiveDpiX
        EffectiveDpiY = [int]$_.EffectiveDpiY
        EffectiveScale = [double]$_.EffectiveScale
        PreferredScalePercent = [int]$_.PreferredScalePercent
    }
})
