; TEKlocity Visual Reports - private Windows x64 setup definition.
; Serviced closure: windows\Build-VisualReportsServicedInstaller.ps1 publishes both applications and stages runtime attribution.
; Do not distribute publicly until the licensing, asset-provenance and release gates close.
; Built with Inno Setup 7.x or Inno Setup 6.3+; Windows-native compilation remains a release gate.

#define VRName "Visual Reports"
#define VRPublisher "TEKlocity LLC"
#define VRVersion "1.0.0"

[Setup]
; Do not change this ID between updates: the uninstaller/upgrade identity must be stable.
AppId=TEKlocity.VisualReports
AppName={#VRName}
AppVersion={#VRVersion}
AppPublisher={#VRPublisher}
AppVerName={#VRName} {#VRVersion}
DefaultDirName={localappdata}\Programs\TEKlocity\Visual Reports
DefaultGroupName=TEKlocity\Visual Reports
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
SetupIconFile=..\src\VisualReports.Designer.Avalonia\Assets\VisualReports.ico
UninstallDisplayIcon={app}\Designer\VisualReports.Designer.Avalonia.exe
OutputDir=..\artifacts\installer\output
OutputBaseFilename=VisualReports-Private-Setup-win-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
SetupLogging=yes

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut for Visual Reports Designer"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
; Keep each self-contained .NET 10 publish isolated to prevent native/managed assembly collisions.
Source: "..\artifacts\installer\publish\Designer\*"; DestDir: "{app}\Designer"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\artifacts\installer\publish\Dashboard\*"; DestDir: "{app}\Dashboard"; Flags: ignoreversion recursesubdirs createallsubdirs
; Deliver the project's existing license and PROVISIONAL notices alongside the binaries.
; Third-party asset provenance and final third-party notices are NOT yet approved.
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\NOTICE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\third_party\NORTHWIND-NOTICE.md"; DestDir: "{app}\Legal"; Flags: ignoreversion
Source: "..\third_party\NORTHWIND-LEGACY-PORTRAITS-NOTICE.md"; DestDir: "{app}\Legal"; Flags: ignoreversion
; Reproduce license text required for binary redistribution of ANGLE native libraries.
Source: "..\third_party\licenses\ANGLE-LICENSE.txt"; DestDir: "{app}\Legal"; Flags: ignoreversion
Source: "..\third_party\licenses\MIT-LICENSE.txt"; DestDir: "{app}\Legal"; Flags: ignoreversion
; Exact vendor-provided notice texts, not a substitute for legal approval.
Source: "..\third_party\licenses\vendor\*"; DestDir: "{app}\Legal\Vendor"; Flags: ignoreversion
Source: "..\third_party\licenses\vendor-inventory.json"; DestDir: "{app}\Legal"; Flags: ignoreversion
Source: "..\third_party\VENDOR-NOTICE-SUPPLEMENT.md"; DestDir: "{app}\Legal"; Flags: ignoreversion
Source: "..\third_party\THIRD-PARTY-NOTICES.md"; DestDir: "{app}\Legal"; Flags: ignoreversion
Source: "..\engineering\OSS-NUGET-DEPENDENCY-INVENTORY-20261110.csv"; DestDir: "{app}\Legal"; Flags: ignoreversion

[InstallDelete]
; Remove only the superseded shortcut on upgrade; keep AppId and user data intact.
Type: files; Name: "{userprograms}\TEKlocity\Visual Reports\Sample Dashboard.lnk"

[Icons]
Name: "{userprograms}\TEKlocity\Visual Reports\Visual Reports Designer"; Filename: "{app}\Designer\VisualReports.Designer.Avalonia.exe"; WorkingDir: "{app}\Designer"
Name: "{userprograms}\TEKlocity\Visual Reports\Visual Reports Sample Dashboard"; Filename: "{app}\Dashboard\VisualReports.Example.PrintPreview.exe"; WorkingDir: "{app}\Dashboard"; IconFilename: "{app}\Designer\VisualReports.Designer.Avalonia.exe"
Name: "{userdesktop}\Visual Reports Designer"; Filename: "{app}\Designer\VisualReports.Designer.Avalonia.exe"; WorkingDir: "{app}\Designer"; Tasks: desktopicon

[Run]
Filename: "{app}\Designer\VisualReports.Designer.Avalonia.exe"; Description: "Launch Visual Reports Designer"; Flags: nowait postinstall skipifsilent
; Offer the already-installed Sample Dashboard on the Finish page as a separate, opt-in choice.
; Keep Designer as the original default launch; do not silently start both applications.
Filename: "{app}\Dashboard\VisualReports.Example.PrintPreview.exe"; Description: "Launch Visual Reports Sample Dashboard"; Flags: nowait postinstall skipifsilent unchecked

; No report documents, %LOCALAPPDATA%\TEKlocity\VisualReports preferences,
; or user-supplied Northwind snapshots are removed on uninstall.
