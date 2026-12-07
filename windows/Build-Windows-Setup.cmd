@echo off
setlocal EnableExtensions DisableDelayedExpansion
rem Build a private, self-contained Windows installer from the current cumulative source.
rem Requires .NET 10 SDK and Inno Setup 7.x or 6.3+ on this Windows BUILD machine only.
rem Do not use this command on the home workstation: run the resulting Setup EXE there.

for %%I in ("%~dp0..") do set "ROOT=%%~fI"
set "STAGE=%ROOT%\artifacts\installer\publish"
set "OUTPUT=%ROOT%\artifacts\installer\output"
set "SCRIPT=%ROOT%\installer\VisualReports.iss"

where dotnet.exe >nul 2>&1
if errorlevel 1 goto :sdkmissing
dotnet --version | findstr /B /C:"10." >nul
if errorlevel 1 goto :sdkmissing

set "ISCC="
rem Inno Setup 7 x64 normally installs under Program Files; 6 is usually x86.
rem Look in standard machine/per-user locations first; the compiler is often absent from PATH.
if defined LOCALAPPDATA if exist "%LOCALAPPDATA%\Programs\Inno Setup 7\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 7\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles%\Inno Setup 7\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 7\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe"
if not defined ISCC if defined LOCALAPPDATA if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if not defined ISCC for /f "delims=" %%I in ('where ISCC.exe 2^>nul') do if not defined ISCC set "ISCC=%%I"
if not defined ISCC goto :innoMissing

if not exist "%SCRIPT%" goto :sourceMissing
if not exist "%ROOT%\LICENSE" goto :sourceMissing
if not exist "%ROOT%\NOTICE" goto :sourceMissing
pushd "%ROOT%"
if errorlevel 1 goto :sourceMissing

echo Visual Reports - Windows installer staging
echo Source: %ROOT%
echo Installer compiler: %ISCC%
echo Building both applications for win-x64, self-contained, without trimming.

rem Only remove this installer-specific generated staging folder, never any source or QA evidence.
if exist "%STAGE%" rmdir /s /q "%STAGE%"
if exist "%STAGE%" goto :failed
mkdir "%STAGE%\Designer" 2>nul
if errorlevel 1 goto :failed
mkdir "%STAGE%\Dashboard" 2>nul
if errorlevel 1 goto :failed
if not exist "%OUTPUT%" mkdir "%OUTPUT%"
if not exist "%OUTPUT%" goto :failed

rem Remove only the previous PRIVATE setup from our generated output folder.
rem This prevents accidentally treating a stale EXE as the current candidate.
set "SETUPFILE=%OUTPUT%\VisualReports-Private-Setup-win-x64.exe"
if exist "%SETUPFILE%" del /q "%SETUPFILE%"
if exist "%SETUPFILE%" goto :failed
if exist "%SETUPFILE%.sha256.txt" del /q "%SETUPFILE%.sha256.txt"
if exist "%SETUPFILE%.sha256.txt" goto :failed

dotnet publish "src\VisualReports.Designer.Avalonia\VisualReports.Designer.Avalonia.csproj" -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -p:PublishSingleFile=false -p:NuGetAudit=false -p:DebugType=None -p:DebugSymbols=false -o "%STAGE%\Designer"
if errorlevel 1 goto :failed

dotnet publish "samples\PrintPreview\VisualReports.Example.PrintPreview.csproj" -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -p:PublishSingleFile=false -p:NuGetAudit=false -p:DebugType=None -p:DebugSymbols=false -o "%STAGE%\Dashboard"
if errorlevel 1 goto :failed

if not exist "%STAGE%\Designer\VisualReports.Designer.Avalonia.exe" goto :failed
if not exist "%STAGE%\Dashboard\VisualReports.Example.PrintPreview.exe" goto :failed
if not exist "%STAGE%\Designer\VisualReports.Designer.Avalonia.runtimeconfig.json" goto :failed
if not exist "%STAGE%\Dashboard\VisualReports.Example.PrintPreview.runtimeconfig.json" goto :failed

rem A local FULL Northwind snapshot is not approved for redistribution. The curated
rem offline subset and images are already embedded in the Samples assembly.
if exist "%STAGE%\Dashboard\northwind.json" del /q "%STAGE%\Dashboard\northwind.json"
if exist "%STAGE%\Dashboard\northwind.json" goto :failed

echo Compiling private setup EXE...
"%ISCC%" "%SCRIPT%"
if errorlevel 1 goto :failed
if not exist "%SETUPFILE%" goto :failed
rem Record the SHA-256 hash of precisely the newly compiled private installer.
certutil -hashfile "%SETUPFILE%" SHA256 > "%SETUPFILE%.sha256.txt"
if errorlevel 1 goto :failed
if not exist "%SETUPFILE%.sha256.txt" goto :failed

echo.
echo BUILD PASS: %SETUPFILE%
echo Installer checksum: %SETUPFILE%.sha256.txt
echo The EXE is an unapproved PRIVATE candidate: native install/uninstall and manual gates remain open.
popd
exit /b 0

:sdkmissing
echo ERROR: .NET 10 SDK was not found. The SDK is needed on the BUILD computer only.
exit /b 1

:innoMissing
echo ERROR: Inno Setup 7.x or 6.3+ command-line compiler ISCC.exe was not found.
echo Install Inno Setup 7 or 6, then run this same command again.
exit /b 1

:sourceMissing
echo ERROR: Visual Reports source or installer definition could not be located.
exit /b 1

:failed
echo ERROR: Installer build failed. Source and previous release-qualification evidence were not modified.
popd
exit /b 1
