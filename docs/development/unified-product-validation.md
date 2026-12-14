# Unified Product Validation

Validation date: 2026-12-14. Test host: Windows 10 Pro 22H2 build 19045.3803, x64.

## Build and Automated Tests

- Clean restore and Release build succeeded after removing generated `build/` output.
- Release non-GUI test suite: 157 passed, 0 failed, 0 skipped; update integration subset: 14 passed.
- Gitee routing/probe/fallback tests passed; SMB signing non-regression tests: 4 passed; GUI package static checks passed. Interactive GUI smoke was not run in this non-interactive session.
- Architecture check and package-layout self-test passed.
- Embedded PowerShell script check: 67 scripts, no syntax errors.

## GUI

The packaged framework-dependent executable was launched without arguments:

- PE subsystem: Windows GUI (`2`), so no extra console is created for normal GUI startup.
- Main window title: `打印机共享修复工具`.
- Window center offset from the display work area: `0 px` horizontally and vertically.
- UI Automation selected the `打印机信息` navigation item successfully.
- `CloseMainWindow` completed and the process exited with code `0`.

## CLI

Commands were run through the packaged `psfix.cmd`:

| Command | Result |
| --- | --- |
| `help` | Exit `0`, Chinese UTF-8 help rendered correctly |
| `version` | Exit `0`, reported `v1.8.0` |
| `plan win10-provider` | Exit `0`, printed the provider plan |
| `run win10-provider` | Exit `0`, preview mode only |
| `invalid-command` | Exit `1`, printed `未知命令` |
| `detect` | Exit `0`, printed system and recommended profile |
| `diag --role provider` | Exit `0`, generated the diagnostic report |
| cancellation of `diag` | Exit `130`, printed `操作已取消` |
| `update --stage` | Exit `1`, GitHub API returned `403 rate limit exceeded` |

The update command reached the GitHub API and produced the expected controlled failure. A successful online update check must be repeated after the API rate limit resets or with an authenticated/high-rate-limit environment.

## Updater Migration

Temporary-directory tests cover:

- successful directory swap and relaunch callback;
- rollback after an injected switch failure;
- exact legacy `psfix-cli-win-x64[-requires-dotnet]` migration into the update backup;
- unrelated `psfix-cli-*` directories remain untouched;
- migration does not run when the application-directory swap fails;
- a simulated old two-directory package becomes the unified one-primary-executable layout.

## GitHub Metadata and Gitee Transport Validation

Validation date: 2026-12-14. GitHub Release metadata remains the version and SHA-256 authority. Gitee Release is a transport-only route selected by observed reachability/latency; the update policy does not use IP geolocation, system region/locale, arbitrary mirrors, a signed update manifest, ECDSA keys, Authenticode, PFX files, publisher certificates, certificate-store changes or update-signing Secrets.

- The previous certificate-free signed-manifest fixture is superseded and is not part of the final update workflow.
- `tools/test-release-checksums.ps1` passed with exact expected release files and rejected empty, missing, duplicate, unknown, malformed and mismatched checksum fixtures.
- `tools/test-release-artifacts.ps1` passed with a synthetic unified ZIP; it accepted the matching `SHA256SUMS.txt` candidate and rejected unrelated signing metadata and a corrupted package.
- The release workflow now separates read-only build checks from the tag-only publish job, requires the tag to match the product version, verifies the candidate, removes stale Release assets, and checks the public Release assets and GitHub-provided ZIP digest.
- Gitee publication/verifier self-tests passed for create/update planning, stale expected attachment removal, missing/duplicate/oversized assets, untrusted URLs and hash mismatch rejection.
- Loopback tests cover Gitee exact tag/filename lookup, GitHub/Gitee latency selection, one safe fallback, Gitee hash mismatch followed by GitHub, both endpoints failing, and unchanged staging/rollback safety.

The disposable packaged-update process evidence from the earlier implementation remains applicable to directory replacement, backup, rollback and restart handling. Final GitHub/Gitee packaged-update and published-release evidence is recorded separately when the release gates pass.

## Printer-Sharing Regression Matrix

All four profiles passed read-only `plan` and `run` preview checks from the packaged `psfix.cmd`:

| Profile | Plan exit | Preview exit |
| --- | --- | --- |
| `win10-provider` | `0` | `0` |
| `win11-provider` | `0` | `0` |
| `win10-consumer` | `0` | `0` |
| `win11-consumer` | `0` | `0` |

Provider and consumer detection both exited `0`. Detailed diagnostic reports were generated for provider and consumer roles; the consumer report correctly warned that no target host had been supplied.

Environment limitations:

- Only one Windows 10 22H2 x64 computer was available.
- The test host had no active LAN connection and no shared printer.
- No Windows 11 client or provider computer was available.
- Real `0x0000011b`, `0x00000709`, `0x00000040`, and `0x00000740` connection scenarios and destructive `--yes` repairs were therefore not re-run on this host. They remain required as a two-machine release acceptance test.

## Runtime Packaging

The framework-dependent product contains `运行前必读-需要安装.NET运行时.txt`, `启动程序.bat`, and the official `https://dotnet.microsoft.com/download/dotnet/10.0` link. The generated archive was approximately `54.4 MB`.

The optional self-contained product was also generated and verified:

- `coreclr.dll` was present.
- `psfix.cmd` was present and `psfix.exe` was absent.
- `PrinterShareFixer.exe help` exited `0`.
- The self-contained archive was approximately `89.6 MB` (`93,940,348` bytes).

The final `release/` directory was then rebuilt with the framework-dependent package only. An actual missing-runtime machine was not available, so the missing-runtime experience was verified from the shipped guidance and launcher rather than by uninstalling .NET from this host.

Final framework-dependent archive SHA-256:

```text
C32FC5CA68B63004D1355F660C29EBD0B044D8265660C669A0EDE9D81A1A05D0
```

## Automatic Update From Previous Layout

A temporary previous-layout package was upgraded by launching the final executable with its internal `--apply-update` arguments. Validation results:

- updater exit code `0`;
- active directory ended with the unified `PrinterShareFixer.exe` and `psfix.cmd`;
- the active sibling `psfix-cli-win-x64-requires-dotnet` directory was removed;
- the backup directory retained the old marker file and `legacy-psfix-cli`;
- the updater launched the executable from the upgraded target directory.

README rollback instructions were updated to cover renaming the failed current directory, restoring the retained `.old-*` directory, and optionally restoring the legacy CLI folder for the previous layout.

### Review hardening

- The updater rejects a staged package outside `%TEMP%\PrinterShareFixer-update`.
- The updater rejects target directories that do not already contain the product exe, managed DLL, and runtime configuration.
- Tests confirm an ordinary writable folder is not renamed or modified when supplied as the update target.
- Relaunch failure is returned as a distinct partial-success state; installed files and the backup remain intact and the user is told to start the app manually.
- The embedded-script checker now normalises 8 interpolated raw-string blocks instead of reporting zero.
- Hosted CI statically validates the GUI PE subsystem, `asInvoker` manifest, runtime files, and icon assets. This check found and fixed an incorrect `UI\Assets` deployment path.
- A manual self-hosted `gui-smoke` workflow now runs the real interactive WinUI test.
