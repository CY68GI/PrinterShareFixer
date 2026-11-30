# Tasks

## 1. Baseline and Unified Project

- [x] 1.1 Record the current GUI startup, CLI `help`/`version` output, repair exit codes, and package layout as the regression baseline; verify the baseline by building the current solution and saving the observed commands and outputs in the implementation notes.
- [x] 1.2 Create `src/PrinterShareFixer/PrinterShareFixer.csproj` from the App project settings and move App, Core, and CLI source into `UI/`, `Core/`, and `Cli/` folders while preserving existing namespaces; verify the unified project builds for `win-x64` in Debug and Release.
- [x] 1.3 Replace the three solution entries with the unified product project and retain the separate test project entry; verify `dotnet restore` and `dotnet build PrinterShareFixer.sln -c Release` complete with the new solution structure.
- [x] 1.4 Add a lightweight architecture check that rejects UI references from `Core/` and `Cli/` and rejects CLI-to-UI calls; verify the check passes on the unified tree and fails on a temporary synthetic violation.

## 2. Unified Entrypoint and Console Behavior

- [x] 2.1 Implement command classification and update-first, CLI-second, GUI-default dispatch in the product entrypoint; verify unit tests cover no arguments, every public command, unknown arguments, and a valid internal update request.
- [x] 2.2 Move the existing CLI command handlers into the unified `Cli/` area without changing their command names, options, or exit-code meanings; verify `help`, `version`, `plan`, and an invalid command through process-level tests.
- [x] 2.3 Implement the Windows console adapter for inherited handles, parent-console attachment, fallback allocation, UTF-8 input/output, and clean stream rebinding; verify CLI output from PowerShell, redirected output, and a no-parent-console launch.
- [x] 2.4 Add `Ctrl+C` cancellation and deterministic cancellation exit handling for long-running CLI operations; verify a process-level cancellation test terminates the child process tree and exits non-zero.
- [x] 2.5 Verify CLI mode never calls WinRT initialization or `Application.Start`; add a test or instrumentation assertion proving no WinUI window or dispatcher is created for command mode.
- [x] 2.6 Change the primary manifest to `asInvoker` and add user-initiated GUI elevation before repairs; verify informational CLI commands run without UAC, unelevated repair is blocked, UAC cancellation keeps the current app usable, and an accepted prompt starts the elevated GUI.

## 3. Independent Automated Tests

- [x] 3.1 Create `tests/PrinterShareFixer.Tests` as a non-shipping xUnit project and reference only the unified product project; verify `dotnet test PrinterShareFixer.sln -c Release` discovers and runs the tests.
- [x] 3.2 Add unit tests for command classification, argument validation, exit-code mapping, and update package selection; verify each contract from `application-entrypoint` and the update-related `portable-release` scenarios has an automated assertion where practical.
- [x] 3.3 Add process-level smoke tests for GUI-default classification, CLI `help` and `version`, invalid input, and console cancellation; verify the tests launch the built executable rather than calling internal methods only.
- [x] 3.4 Document how to run unit, process, package, and manual Windows integration tests; verify every documented command runs as written from a clean checkout.

## 4. Single Product Packaging and Tooling

- [x] 4.1 Add the `psfix.cmd` compatibility launcher that forwards arguments and returns the primary executable's exit code; verify `psfix help` and an invalid command preserve output and exit status.
- [x] 4.2 Change `package.ps1` to publish the unified project once, copy runtime guidance and `psfix.cmd` into the product directory, and create one versioned zip; verify the output has one `PrinterShareFixer.exe`, no `psfix.exe`, and one product archive per runtime mode.
- [x] 4.3 Update GitHub Actions to build, test, publish, and upload the unified framework-dependent package; verify the workflow references no removed project or `psfix-cli` output.
- [x] 4.4 Update `tools/check-scripts.ps1`, `tools/update-changelog.ps1`, packaging guides, and other project-path consumers; verify script checking, changelog generation, and package guide copying succeed with the unified project.
- [x] 4.5 Update README, usage documentation, and release notes for the one-exe/one-zip layout and the breaking removal of `psfix.exe`; verify every documented GUI and CLI command matches the produced package.
- [x] 4.6 Add package-layout verification to the test or CI flow; verify it fails when a second primary executable or missing runtime guide is introduced.

## 5. Automatic Update Migration

- [x] 5.1 Keep the existing `requires-dotnet` asset naming, version comparison, SHA-256 validation, staging, replacement, rollback, and relaunch behavior; verify existing updater tests still pass after project consolidation.
- [x] 5.2 Implement rollback-safe migration of a known legacy sibling `psfix-cli-*` directory only after a successful application-directory swap; verify success moves it into the retained update backup without affecting unrelated sibling directories.
- [x] 5.3 Add temporary-directory tests for successful legacy cleanup, failed app-directory switch, unrelated `psfix-cli` names, and rollback; verify no destructive cleanup occurs on failure.
- [x] 5.4 Test the updater against a simulated previous two-executable package and the unified package; verify the active layout ends with one primary executable, the compatibility launcher, and no active `psfix-cli` folder.

## 6. Remove Legacy Product Projects

- [x] 6.1 Remove the old App, Core, and CLI project files only after the unified project, tests, package, and updater migration pass; verify `rg` finds no build or packaging reference to the removed project paths.
- [x] 6.2 Clean generated outputs and run a from-scratch restore, Release build, and full test suite; verify no stale App/Core/CLI assemblies or `psfix.exe` are required.
- [x] 6.3 Review the final source tree to confirm one product project, one primary executable definition, and separate `UI/`, `Core/`, `Cli/`, and `tests/` boundaries; verify the architecture check passes.

## 7. End-to-End Release Validation

- [x] 7.1 Build the framework-dependent product and verify GUI launch, no extra console window, centered window behavior, navigation, and clean process exit.
- [x] 7.2 Verify CLI `detect`, `plan`, `run` preview, `diag`, `version`, `update --stage`, `help`, cancellation, UTF-8 output, and exit codes from the packaged directory.
- [x] 7.3 Run the printer-sharing regression matrix for Windows 10/11 provider and consumer profiles; verify the repair and diagnostic behavior is unchanged and record any environment-dependent limitations.
- [x] 7.4 Test the framework-dependent runtime-missing guidance and the optional self-contained package; verify the zip sizes, extracted layouts, `psfix.cmd`, and official runtime download link.
- [x] 7.5 Perform an automatic update from the previous release layout to the unified release and verify backup retention, restart, and manual rollback instructions.
- [x] 7.6 Review the final diff, update the version/changelog if required, and confirm no generated binaries are added to source control.

## 8. Review Fixes

- [x] 8.1 Harden the internal updater so it accepts only a staged package under `%TEMP%\PrinterShareFixer-update` and a target containing the existing product executable/runtime files; verify valid products update and arbitrary writable directories are rejected without being renamed.
- [x] 8.2 Separate directory installation from relaunch outcome, handle null or failed `Process.Start`, return a distinct partial-success result, show a manual-start recovery message, and verify installed files and backup remain intact.
- [x] 8.3 Fix the script checker's interpolation capture, add a hosted-CI GUI package check for PE subsystem, asInvoker manifest and assets, and verify CI fails when the GUI subsystem or expected product files are wrong.
- [x] 8.4 Add a manually dispatched self-hosted interactive Windows GUI smoke workflow and documentation; verify the workflow references the GUI test explicitly and the default hosted workflow remains non-interactive.

## Workflow follow-up

- Review and approve the implementation diff before publishing a release.
- Archive this OpenSpec change after all release-validation tasks and project review requirements are satisfied.
