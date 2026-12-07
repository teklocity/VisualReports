> **Historical engineering record only.** Do not use its version, commands or pending qualification statements as current instructions. See the repository `README.SDK.md` and `docs/articles/release-status.md` for the current eight-package preview.2 baseline.

# Native WinForms — NuGet-only Preview (PRIVATE, not Windows qualified)

Target: **.NET 10 Windows Forms**, no Avalonia host. This is an independent NuGet-only sample; neither the Designer executable nor Visual Reports source nor an installer is needed by the consuming application. This source has NOT YET passed an actual WindowsDesktop package build or Windows UI acceptance.

After a real Windows `VisualReports.Preview.WinForms` build/pack passes, provide all eight private Visual Reports nupkgs together with an approved third-party NuGet feed. On native Windows .NET SDK 10, run from this directory:

```powershell
dotnet restore .\VisualReports.Example.NuGetWinFormsPreview.csproj --source "<PRIVATE_FEED>" --source "<APPROVED_THIRD_PARTY_FEED>" -p:NuGetAudit=false
dotnet build .\VisualReports.Example.NuGetWinFormsPreview.csproj -c Release --no-restore
dotnet run --project .\VisualReports.Example.NuGetWinFormsPreview.csproj -c Release --no-build
```

Commit the generated `packages.lock.json` **after** an actual native WinForms package restore, then run `dotnet restore --locked-mode` on subsequent acceptance runs. Never fabricate a lockfile before the package exists.

The host composes a report through `ReportExecution.SetValue()`/`PrintSection()` and embeds `ReportPreviewControl` inside a native Windows Forms panel; it offers a separate native `ReportPreviewForm`, report replacement, and view-only mode. It does **not** print automatically. For an optional narrow GUI smoke, set `VR_NUGET_WINFORMS_SMOKE_OUTPUT` to a writable file path before launching; verify `PASS` in that file. This does not replace real PDF/printer/DPI/accessibility/lifecycle qualification.

No Archy/Visual Reports standalone app or service dependencies; no public distribution or production authorization.
