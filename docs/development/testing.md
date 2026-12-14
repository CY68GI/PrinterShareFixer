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

The test project is not part of the shipped product. It covers command classification, exit codes, cancellation, elevation decisions, GitHub/Gitee update transport selection, mandatory GitHub SHA-256, certificate-free unsigned packages, download/ZIP limits, trusted redirects, source-tree cleanup, and process-level CLI/GUI smoke tests.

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

## Update Delivery Tests

The update tests use in-memory HTTP handlers and loopback fixtures, so they do not depend on GitHub availability:

```powershell
dotnet test tests\PrinterShareFixer.Tests\PrinterShareFixer.Tests.csproj --filter "FullyQualifiedName~Update"
```

The deterministic end-to-end update suite uses real loopback `TcpListener` HTTP fixtures and is tagged `UpdateIntegration`:

```powershell
dotnet test tests\PrinterShareFixer.Tests\PrinterShareFixer.Tests.csproj --filter "Category=UpdateIntegration"
```

This suite covers the canonical GitHub metadata/digest path, Gitee exact-tag/asset lookup, transport probing, one safe fallback, integrity rejection and replacement safety. It opens only dynamic `127.0.0.1` ports and can run fully offline. The loopback handler maps canonical GitHub and Gitee test endpoints; it does not model a user-defined mirror or a project-operated proxy.

Coverage includes:

- release metadata belonging to the expected repository and tag;
- Gitee Release metadata must match the exact GitHub tag and ZIP filename; Gitee digest fields are ignored as authority;
- concurrent GitHub/Gitee endpoint probes select the lower-latency reachable endpoint without IP or region detection;
- one bounded fallback between the two matching endpoints, with no arbitrary source URLs;
- Gitee staging and Gitee hash mismatch followed by the GitHub path;
- HTTP/network/timeout failure and both manual Release links;
- missing/malformed/truncated/mismatched SHA-256 and cleanup of rejected artifacts;
- unsigned executable acceptance when the ZIP matches the GitHub metadata digest;
- oversized HTTP responses, excessive extracted size/file counts, duplicate paths, and ZIP traversal;
- staged products entering the unchanged `UpdateApplier` staging/backup/rollback path;
- restart-failure exit behavior and installed-but-not-relaunched partial success;
- `update --json`, help, and argument-error exit codes.

Update fixtures are intentionally unsigned. Acceptance depends on GitHub release metadata, the required GitHub digest for the ZIP, and a matching locally computed SHA-256, not Authenticode or a separate manifest signature.

## Release Pipeline Checks

Run the deterministic release-script tests before tagging:

```powershell
pwsh -NoProfile -File tools/test-release-checksums.ps1
pwsh -NoProfile -File tools/test-release-artifacts.ps1
pwsh -NoProfile -File tools/test-gitee-release-artifacts.ps1
```

The checksum test rejects empty, missing, duplicate, unknown, malformed and mismatched entries. The artifact test builds a synthetic unified ZIP, verifies generator/checker agreement, and rejects unrelated signing metadata or a checksum mismatch. The Gitee tests cover create/update planning, stale expected attachment removal, missing/duplicate/oversized assets, untrusted URLs and hash mismatches without network access. See `docs/development/releasing.md` for the tag workflow and public-release verification.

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
8. Block GitHub, then verify the GUI and `update --stage --json` retain the normal application state and show the canonical manual download URL.
9. In the loopback fixture, replace the ZIP bytes without updating GitHub metadata and verify SHA-256 rejection deletes the staged file and does not start `UpdateApplier`.
10. Stage an unsigned executable whose ZIP matches the trusted GitHub metadata and verify the update is accepted without certificate installation.

Record the Windows build, printer model, network type, provider name/IP, selected profile, exit code, and report path for each run.
