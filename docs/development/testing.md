# Testing Guide

## Prerequisites

- Windows 10 1809 or later, or Windows 11, x64.
- .NET 10 SDK.
- PowerShell 7 for the architecture and packaging helper scripts.
- An interactive desktop session for the WinUI process smoke test and manual UAC checks.

## Restore and Build

```powershell
dotnet restore PrinterShareFixer.sln
dotnet build PrinterShareFixer.sln -c Release --no-restore
```

## Unit and Process Tests

```powershell
dotnet test PrinterShareFixer.sln -c Release --no-restore
```

The test project is not part of the shipped product. It covers command classification, exit codes, cancellation, elevation decisions, update asset selection, and process-level CLI/GUI smoke tests.

On a non-interactive CI agent that cannot create a desktop window, run the non-GUI tests with:

```powershell
dotnet test PrinterShareFixer.sln -c Release --no-restore --filter "FullyQualifiedName!~GuiProcessTests"
```

## Interactive GUI CI

The regular GitHub-hosted build runs the non-GUI suite plus static GUI package checks. A real WinUI window test requires an interactive desktop and is provided by the manual `gui-smoke` workflow.

The runner must be self-hosted on Windows x64 and expose the labels:

```text
self-hosted, windows, x64, gui
```

Start the workflow manually from GitHub Actions and run it before publishing a release. It restores, builds Release, and executes only `GuiProcessTests`. This keeps the hosted workflow deterministic while making GUI verification an explicit release gate rather than an undocumented exclusion.

## Architecture Check

```powershell
pwsh -NoProfile -File tools/check-architecture.ps1
pwsh -NoProfile -File tools/check-architecture.ps1 -SelfTest
```

The check rejects WinUI references from `Core/` and `Cli/` and rejects UI-to-CLI references. The self-test creates a temporary synthetic violation and confirms it is rejected.

## Publish Smoke Test

```powershell
dotnet publish src/PrinterShareFixer/PrinterShareFixer.csproj -c Release -r win-x64 --self-contained false -p:WindowsAppSDKSelfContained=true -p:Platform=x64 -o build/package-smoke
$result = Start-Process -FilePath build/package-smoke/PrinterShareFixer.exe -ArgumentList help -Wait -PassThru
if ($result.ExitCode -ne 0) { throw "CLI smoke test failed: $($result.ExitCode)" }
```

The published directory must contain `PrinterShareFixer.exe`, required DLLs, and `Assets/`. It must not contain a separately built `psfix.exe`; the final portable package adds `psfix.cmd` during packaging.

```powershell
pwsh -NoProfile -File tools/check-package.ps1 -RequireRuntimeGuide
pwsh -NoProfile -File tools/check-package.ps1 -SelfTest
```

The package check rejects a missing or duplicated primary executable, a legacy `psfix.exe`, a missing `psfix.cmd`, and a framework-dependent package without runtime guidance.

```powershell
pwsh -NoProfile -File tools/check-gui-package.ps1
pwsh -NoProfile -File tools/check-gui-package.ps1 -SelfTest
```

The hosted-CI GUI package check verifies the exe uses the Windows GUI PE subsystem, the application manifest requests `asInvoker`, and the packaged icon assets exist. The self-test verifies a console-subsystem executable and missing GUI asset are rejected.

## Manual Windows Integration

Run these checks on two computers on the same trusted private LAN:

1. On the computer with the printer, launch the GUI and verify the unelevated banner explains that repair requires administrator rights.
2. Start a repair while unelevated, cancel UAC, and verify the current window remains usable.
3. Start the repair again, accept UAC, and verify the elevated GUI opens with the repair page.
4. Run `win10-provider` and `win11-provider` from the provider computer and verify services, firewall rules, network profile, SMB policy, and shared-printer detection.
5. Run `win10-consumer` and `win11-consumer` from the client computer with the provider hostname/IP and verify connectivity and error-code reporting.
6. Generate a diagnostic report from both roles and confirm the file contains the expected sections and no unexpected credential material.
7. Test the common failures `0x0000011b`, `0x00000709`, `0x00000040`, and `0x00000740` with the documented provider/consumer setup.

Record the Windows build, printer model, network type, provider name/IP, selected profile, exit code, and report path for each run.
