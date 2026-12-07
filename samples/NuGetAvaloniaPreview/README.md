> **Historical engineering record only.** Do not use its version, commands or pending qualification statements as current instructions. See the repository `README.SDK.md` and `docs/articles/release-status.md` for the current eight-package preview.2 baseline.

# Independent NuGet-only Avalonia embedding sample (PRIVATE)

This .NET 10 executable contains **no `ProjectReference`**, no Archy code, and requires **no standalone Visual Reports installation**. References the seven approved-for-*private-testing* compiled Visual Reports package files and Avalonia Desktop/Fluent dependencies. Use `dotnet restore` against the private SDK feed and an approved third-party NuGet source, then `dotnet run` to view an embedded `ReportPreviewControl` inside its own window. No separate Preview application starts.

Example from solution root (adapt paths to your private feed):

```powershell
dotnet restore samples/NuGetAvaloniaPreview/VisualReports.Example.NuGetAvaloniaPreview.csproj --source C:\PrivateNuGetFeed --source C:\ApprovedThirdPartyFeed -p:RestorePackagesWithLockFile=true
dotnet run --project samples/NuGetAvaloniaPreview/VisualReports.Example.NuGetAvaloniaPreview.csproj -c Release --no-restore
```

Run `dotnet restore --locked-mode` after generating the committed `packages.lock.json`; a changed graph must fail closed. **Windows qualification still pending:** test package-only hosting at the installed desktop's DPI, keyboard/Narrator/high-contrast, Save PDF and Print Setup dialog ownership, real small-job printing/cancellation (only with deliberate queue selection), report switch/detachment and disposal. Preserve previously accepted standalone Designer/Preview tests; no high-volume physical printer stress is required for this gate. Close without printing if no printer is configured. Do not publish or integrate into Archy without owner approval.
