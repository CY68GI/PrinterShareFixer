# Proposal

## Why

The product is currently split across three projects and two executable outputs even though the WinUI app and CLI share the same repair engine. This duplicates build and packaging work, creates two runtime layouts, and makes versioning and automatic updates harder to reason about. Consolidating the shipped product into one project and one primary executable will simplify releases while preserving internal UI/Core/CLI boundaries.

## What Changes

- Replace the three product projects with one `PrinterShareFixer` product project and one `PrinterShareFixer.exe`.
- Preserve internal `UI/`, `Core/`, and `Cli/` folders and the existing namespace boundaries so the merge does not become a single unmodular file tree.
- Route the unified executable in this order: internal update mode, CLI command mode, then WinUI mode when no command is supplied.
- Keep the GUI behavior unchanged: double-clicking the executable without arguments opens WinUI without an extra console window.
- Run the primary executable as `asInvoker` so help, version, detection, planning, and diagnostics remain usable without elevation; request administrator rights only when the GUI needs to perform repairs.
- Expose the existing `detect`, `plan`, `run`, `version`, `update`, `diag`, and `help` commands through the unified executable.
- Provide a small `psfix.cmd` compatibility wrapper in the portable package so existing command habits continue to work.
- **BREAKING** Remove the separately built `psfix.exe`; integrations that require that exact executable path or process name must use `psfix.cmd` or `PrinterShareFixer.exe`.
- Produce one portable product directory and one zip archive instead of publishing App and CLI outputs separately.
- Keep the framework-dependent packaging model and the existing runtime-missing guidance.
- Add a separate, non-shipping automated test project; it is not considered a second product project.
- Update build, packaging, script-checking, changelog, release, and automatic-update flows to use the unified project and package.
- Harden the internal updater so it only replaces a validated product directory and reports restart failures separately from file-installation failures.
- Verify the GUI release layout in hosted CI and provide a separate interactive Windows GUI smoke workflow.

## Capabilities

### New Capabilities

- `application-entrypoint`: Defines how one executable selects update, CLI, and GUI modes, including console output, exit codes, cancellation, and compatibility behavior.
- `portable-release`: Defines the user-visible packaging and update guarantees for a single primary executable delivered in one portable zip.

### Modified Capabilities

None. The project currently has no durable capability specs.

## Impact

- Solution and project structure under `src/`.
- WinUI entry point, CLI command host, namespaces, assets, and application identity.
- Application manifest, GUI elevation prompt, and administrator-restart flow.
- `package.ps1`, GitHub Actions, script-checking and changelog tools, README, usage documentation, and release asset naming.
- Automatic-update package discovery and migration from the previous two-executable layout.
- A new `tests/` project that validates the unified entrypoint and portable-release contracts without being included in shipped output.
