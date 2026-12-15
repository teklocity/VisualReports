# Visual Reports — private Windows setup (x64)

This directory contains the **Windows setup project** and build integration for Visual Reports v1.0. It is included in the complete `.slnx` solution as an *installer solution item*, not as a .NET project. The installer is an **unapproved, unsigned, private engineering artifact** until the product owner closes the manual release, license and asset-provenance gates.

## Serviced 1.0.0 release-closure build (authoritative Git source)

Use `windows/Build-VisualReportsServicedInstaller.ps1` from the reviewed, committed
private repository tree. It requires Windows x64, Git, Python 3.11+, the exact local
Windows SDK ZIP 10.0.405 and an existing Inno Setup 6.3+ (6.x) or 7.x compiler.
Automatic selection prefers and requires the historically qualified 6.7.3; use
`-ISCC` with a full path to explicitly choose another supported compiler (including
7.1.1). `-Python` accepts a full path to a functioning Python 3.11+ interpreter;
normal discovery checks installed runtimes, including launcher/manager listings,
and skips generic Microsoft Store shortcuts. The common `Invoke-ServicedPreflight.ps1`
validates actual Python execution, compiler engine version via an Inno no-output
probe (not PE version metadata), exact SDK/reference hashes, build volume capacity,
and the NuGet service indices before SDK extraction. The external APPLY operation
uses these same helpers before any patch/commit and pushes only after a successful
private installer build. The capacity estimate is a conservative minimum; service
connectivity is not a replacement for the actual online audit. No silent upgrade
or installation. The SDK is verified and extracted
side-by-side, not installed. The owner-supplied external reference directory contains
only the accepted December 10 hosted SBOM/preflight JSONs, expected package archive
fingerprints, and December 11 verified SDK legal documents. Their hashes are pinned
in the script. Retain that directory with private release evidence, not in Git.

```powershell
powershell.exe -NoProfile -File .\windows\Build-VisualReportsServicedInstaller.ps1 `
    -ReferenceRoot '<external verified reference directory>' `
    -ExpectedTree '<reviewed 40-character Git tree hash>'
```

The reviewed tree hash is provided with the release delivery. The script requires a
clean tracked checkout descended from the qualified December 10 commit; it exports
and verifies every committed Git blob in an isolated workspace. It uses the existing
five-scope online audit, two self-contained publishes without a duplicate restore,
source/payload verifiers, existing Inno definition and source-controlled attribution
helper. Exact Microsoft notices are staged in `Runtime-Legal` under each application,
then included by the existing recursive installer mapping. Final legal adequacy is
still an owner decision. The build binds its generated manifests, logs and unsigned
installer hash to the actual Git commit/tree. The actual compiler banner must match the preflight engine, and the installer must be unsigned. The historical December 1 installer
is never overwritten. No package creation, remote operations, installation, signing,
or distribution is performed. Native installed acceptance remains separate.

The older command below remains a private development/historical build mechanism;
it does **not** satisfy the serviced release closure provenance and attribution gate.

## Build the setup EXE on a Windows development computer (legacy private development)

Requirements on the **build** computer:

- Windows 10/11 x64, .NET **10 SDK** with access to the application's NuGet dependencies and Windows x64 runtime packs.
- **Inno Setup 7.x (including 7.1.1) or Inno Setup 6.3+** command-line compiler (`ISCC.exe`). Inno Setup is a build tool and is not shipped to end users. Check its current license/commercial-use terms and install it separately. The Inno Setup authors request that eligible commercial users purchase a commercial license; this is a TEKlocity release/administrative decision, not automatically satisfied by using the tool.
- Network access for Windows runtime packs the first time `dotnet publish -r win-x64 --self-contained true` restores them. The supplied offline Avalonia package archive may not contain those packs.

From the extracted `VisualReports` source root (in any user-writable location), execute **one** command in Command Prompt or PowerShell:

```cmd
.\windows\Build-Windows-Setup.cmd
```

The command publishes two independent, **self-contained** .NET 10 Windows x64 applications (no developer SDK or separate .NET runtime required on the installation machine) and compiles:

`artifacts\installer\output\VisualReports-Private-Setup-win-x64.exe`

The same folder also receives `VisualReports-Private-Setup-win-x64.exe.sha256.txt` containing the Windows `certutil` SHA-256 result. **Every run removes the previous private setup output before compiling** to prevent accidental reuse of a stale EXE.

It does **not** modify the report engine, original source, Windows qualification evidence, or user data. It only replaces the temporary `artifacts\installer\publish` staging directory. No test harness is introduced. The setup EXE cannot be considered tested merely because compilation succeeds.

The package includes:

- **Visual Reports Designer** with a Start Menu shortcut and optional desktop shortcut.
- **Visual Reports Sample Dashboard** with a Start Menu shortcut, showing the bundled, offline Northwind sample reports and Print Preview.
- **Setup Finish page:** The existing **Launch Visual Reports Designer** choice remains selected by default. A new, **unchecked** **Launch Visual Reports Sample Dashboard** choice lets you open the Dashboard immediately after setup. Select either or both; unattended/silent installation launches neither.
- Separate self-contained native/runtime dependencies per executable.
- Root `LICENSE` (Apache-2.0), provisional `NOTICE`, Northwind provenance notices and preliminary NuGet inventory as installed legal reference files. Their presence does **not** constitute license/provenance clearance.
- A separately verified ANGLE native-library binary-redistribution license copy at `Legal\ANGLE-LICENSE.txt`. Other dependency notices remain subject to review.
- Per-user install and standard Windows Uninstall registration, with no administrator rights requested by default.

The **full optional Northwind database export** (`northwind.json`) is deliberately excluded even if present on the build machine, pending data rights and provenance review. The curated subset remains embedded as before. No automatic PDF is generated by launching the Dashboard.

## Installed machine acceptance — mandatory before public release

Use a separate Windows machine for acceptance, not a source-directory `dotnet run` session. For the planned home-workstation check:

1. Save the private Setup EXE to the machine, note its SHA-256, and run it. Confirm Windows recognizes its publisher as **unverified/unsigned** at this stage (code signing is not yet approved).
2. Install as the current user and confirm **Visual Reports Designer** and **Visual Reports Sample Dashboard** appear under the TEKlocity Start Menu group. Verify that both launch without the .NET SDK.
3. Use Designer to create a *disposable* `.vr.json`, Save As, close/open, change and Save. Confirm no installation-directory writes are needed.
4. Open the Dashboard, run **Northwind Sales Overview**, test Preview and **Save PDF…**. Compare the PDF with Preview.
5. Verify user settings live outside `{app}` at `%LOCALAPPDATA%\TEKlocity\VisualReports\workspace-panes.json`. Report JSONs and exported PDFs stay in user-selected paths.
6. Later, complete physical printing from an installed build on the home workstation. This is explicitly **deferred, not waived**.
7. Close both apps; run the installer again to test a same-version repair/reinstall. Then uninstall from Windows Settings. Check shortcuts/application files are removed and personal report files and user preferences are **preserved**.
8. Record Windows edition/build, architecture, setup EXE hash, install/upgrade/uninstall observations and screenshots/error text. **Nothing is accepted automatically.**

## Design constraints

- There is **no** `.vr.json` file association or shell registration; users open reports explicitly from Designer.
- The installer does **not** overwrite or delete report documents, `%LOCALAPPDATA%` preferences, or user-supplied data; it never writes under the source tree on the installed machine.
- The installation is **per user**. A machine-wide deployment, elevation/IT packaging policy, signing, and patch/update distribution require separate owner approval.
- Dependency trimming, single-file extraction, auto-updaters and telemetry are **not** enabled.
- TEKlocity has selected **Apache-2.0** and included the root `LICENSE` plus a provisional `NOTICE`. This **release-safe review fork** replaces all nine legacy Northwind employee portraits and two other sample photos/badges with first-party synthetic graphics. Other release licensing/security gates are not closed. This still blocks public release.

## Verification boundary

The `.iss` file and build script are versioned source, not an already-built Windows installer. A Linux desktop build cannot compile or execute an Inno Windows setup or provide native install/uninstall evidence. Build/installer compilation and installed Windows behavior must be verified on Windows and recorded separately; these tests are not represented as passed here.

## November 13 installer hardening note

The previous build command only searched Inno Setup **6** installation folders and could falsely report `ISCC.exe` missing on a machine equipped only with **7.1.1**. The build command now searches 7.x and 6.x (including per-user folders) and records a SHA-256 hash of the newly built private installer. This update has been source-inspected on Linux but **not compiled or executed on Windows**. No changes were made to the .NET application, report engine, native printing API or report formats. Before calling any Windows installer test PASS, follow `engineering/RC-PRODUCTION-DISTRIBUTION-GATES-20261113.md` on a disposable test installation; do not overwrite an accepted production-like installation solely for QA.
