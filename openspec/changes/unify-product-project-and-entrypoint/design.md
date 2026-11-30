# Design

## Context

See `proposal.md` for motivation and the two capability specs for required behavior. The current WinUI project uses a custom `Program.Main` to run the updater before initializing WinUI, while the CLI project has a separate asynchronous console entry point. The current package publishes App and CLI into sibling directories and then wraps both in one zip. WinUI is unpackaged, uses `WinExe`, and keeps Windows App SDK self-contained while remaining dependent on the .NET runtime.

## Goals / Non-Goals

**Goals:**

- Produce one product project and one primary executable while retaining logical `UI/`, `Core/`, and `Cli/` boundaries.
- Preserve GUI, CLI, repair, diagnostic, update, and framework-dependent runtime behavior.
- Make the portable zip and automatic-update layout deterministic and testable.
- Keep test code outside shipped output.

**Non-Goals:**

- Change repair profiles, diagnostic contents, or printer-sharing algorithms.
- Introduce MSIX, an installer service, or a new deployment platform.
- Produce one physical file through `PublishSingleFile`.
- Keep a separately built `psfix.exe`.

## Decisions

### Use one WinUI product project with folder-level modules

Create `src/PrinterShareFixer/PrinterShareFixer.csproj` based on the current App project settings. Move the existing Core and CLI source into `Core/` and `Cli/` folders inside the product project, while keeping the current namespaces to minimize code churn. UI files remain under `UI/` or the existing App-specific folders.

The single project remains `WinExe`, `UseWinUI=true`, `WindowsPackageType=None`, and `WindowsAppSDKSelfContained=true`. This preserves the WinUI build and update model.

Alternatives considered:

- Keep Core plus a combined App/CLI project: stronger test isolation, but does not meet the requested one-product-project structure.
- Keep all three projects and only merge the zip: preserves modularity, but leaves duplicate builds, versions, and executable outputs.
- Use `PublishSingleFile`: rejected because WinUI and Windows App SDK contain native and asset files that are not reliably represented as one physical executable.

### Preserve internal dependency direction

The logical dependency direction remains:

```text
UI --> Core
Cli -> Core
Core -> Windows and GitHub update boundaries
```

UI and CLI must not call each other. Shared models and repair behavior stay under `Core/`. Folder-level boundaries and namespace checks prevent the single project from becoming an unstructured monolith.

### Use one synchronous dispatcher with an async CLI host

The unified `Program.Main` remains the process entry point and dispatches in this order:

```text
valid internal update request -> updater
recognized or unknown public arguments -> CLI host
no arguments -> WinUI
```

The CLI host remains asynchronous, but the entry point waits for it synchronously before process exit. This avoids changing the STA/COM setup required by the GUI path and avoids creating a WinUI synchronization context for CLI commands. CLI internals must not depend on a UI dispatcher.

Unknown arguments are treated as invalid CLI input rather than silently opening the GUI. This makes automation failures visible and preserves deterministic exit codes.

### Add a dedicated console session for CLI mode

Because the product project is `WinExe`, CLI mode will use a small Windows console adapter:

- Reuse inherited standard handles when the process was launched with redirected output.
- Otherwise attach to the parent console.
- Allocate a console only when no parent or usable handles exist.
- Rebind standard input, output, and error to the usable handles.
- Register a `Ctrl+C` handler that cancels the active command and returns a non-zero cancellation code.

The adapter is only activated for CLI and updater diagnostics that need console output; normal GUI startup does not allocate a console.

### Use asInvoker with on-demand GUI elevation

The unified executable changes its application manifest from `requireAdministrator` to `asInvoker`. This keeps informational CLI commands and read-only diagnostics available to standard users. The WinUI surface continues to show the existing unelevated warning and offers an administrator restart before repairs. UAC cancellation leaves the current process running and does not start another restart attempt.

Alternatives considered:

- Keep `requireAdministrator`: simplest, but every CLI command would trigger UAC and automation would regress from the previous `psfix.exe` behavior.
- Auto-elevate whenever the GUI starts: preserves the old launch prompt, but makes informational GUI usage depend on UAC and is not truly on demand.
- Split manifests into separate executables: would preserve both behaviors but violates the one-primary-executable requirement.

### Keep one portable product directory and one archive

The publish output becomes one product directory containing `PrinterShareFixer.exe`, required DLLs, `Assets/`, documentation, the runtime launcher, and `psfix.cmd`. The release script invokes `dotnet publish` once and archives that directory once.

`psfix.cmd` forwards all arguments and exits with the primary executable's exit code. It is a compatibility launcher, not a second product build.

### Keep the existing update asset contract where possible

The existing `requires-dotnet` filename distinction and SHA-256 flow remain unchanged so users of the previous release can discover and stage the new package. The unified archive continues to use the stable `PrinterShareFixer-<version>-win-x64[-requires-dotnet].zip` naming.

### Handle migration from the old two-directory package

The updater currently replaces only the directory containing `PrinterShareFixer.exe`. Updating from the old package therefore would not automatically remove the sibling `psfix-cli-*` directory. The update migration must:

1. Complete the normal staged replacement and rollback-capable app-directory swap first.
2. Detect only the known legacy sibling directory pattern next to the target app directory.
3. Move that legacy directory into the successful update backup rather than deleting it immediately.
4. Leave failed updates untouched so the old layout remains usable.

The migration is covered by a temporary-directory test and must not remove arbitrary directories.

### Keep tests outside the shipped product

Add `tests/PrinterShareFixer.Tests` as a non-shipping xUnit project. Tests cover pure command classification and exit-code mapping, updater package selection and legacy-directory migration, and process-level smoke tests against the built executable for `help`, `version`, and invalid arguments. Package-layout validation confirms there is one primary executable and no `psfix.exe`.

Alternatives considered:

- Put tests inside the product project: fewer projects, but test dependencies and source would risk leaking into the shipped artifact.
- Rely only on manual testing: rejected because console attachment and update migration are easy to regress.

### Validate update targets before any directory move

Because the primary executable runs as `asInvoker`, the internal update command must not expose a general-purpose directory-replacement primitive. Before creating incoming or backup directories, the updater validates that:

- the staged package is under `%TEMP%\PrinterShareFixer-update`;
- the staged package contains both `PrinterShareFixer.exe` and `PrinterShareFixer.dll`;
- the target contains an existing `PrinterShareFixer.exe` and `PrinterShareFixer.dll`;
- the staged and target directories remain separate and non-nested.

Tests cover rejection of arbitrary writable directories and acceptance of a realistic previous product layout. The validation is intentionally layout-based rather than install-path-based because the application is portable and may be extracted to a user-selected folder.

### Treat restart separately from installation

Directory replacement and process relaunch are separate outcomes. After a successful swap, a relaunch exception or null process result is recorded as `installed but restart failed`; the installed files and retained backup remain in place. The updater shows a specific recovery message and returns a distinct non-success code rather than claiming the original directory was untouched.

### Split static and interactive GUI verification in CI

Hosted Windows CI verifies the packaged executable's GUI subsystem, asInvoker manifest, assets, layout, and command behavior without requiring an interactive desktop. A separate manually dispatched workflow targets a self-hosted Windows runner with an interactive desktop to execute the real WinUI window smoke test. This avoids silently excluding GUI validation while keeping the default hosted build reliable.

The script checker is also corrected to use the actual captured interpolation group, and its output must report the interpolated blocks rather than always reporting zero.

### Migrate in stages and remove old projects last

Create and build the unified project before changing packaging. Then update the entrypoint and tests, then packaging and tooling, and only remove the old projects after GUI, CLI, diagnosis, update, and package smoke tests pass. This keeps a working build available throughout the migration.

## Risks / Trade-offs

- **WinExe suppresses normal console output** -> Use explicit console attachment plus process-level tests from PowerShell and CMD.
- **WinUI dependencies make unit-test startup heavier** -> Keep command parsing and package selection in plain .NET types and use a small number of process-level integration tests.
- **Old `psfix-cli-*` folders survive automatic update** -> Move only the known legacy sibling into the update backup after a successful swap; test both success and rollback.
- **Merging projects weakens architectural boundaries** -> Preserve namespaces, folder rules, dependency direction, and tests; reject UI references from Core and CLI.
- **CLI startup may initialize WinUI unexpectedly** -> Dispatch before calling WinRT or `Application.Start`, and verify with process tests that CLI mode creates no window.
- **Tooling paths and release names can drift** -> Centralize product/project/package paths in build scripts and validate the produced zip in CI.
- **Removing `psfix.exe` breaks some automation** -> Ship `psfix.cmd`, document the breaking change, and retain the same commands and exit codes.
- **Unelevated GUI users cannot complete repairs** -> Keep the current permission banner, offer administrator restart, and block repair start until an elevated instance is active.
- **Single project slows independent Core reuse** -> Accepted for this product; Core remains a logical boundary and can be extracted again if a real external consumer appears.

## Migration Plan

1. Create the unified product project and move source files while preserving namespaces.
2. Implement update-first, CLI-second, GUI-default dispatch and console handling.
3. Add the separate test project and verify GUI, CLI, cancellation, and updater behavior.
4. Change packaging, CI, changelog generation, script checks, and documentation to the unified project.
5. Add `psfix.cmd` and legacy `psfix-cli-*` cleanup with rollback-safe tests.
6. Produce and inspect both framework-dependent and optional self-contained packages.
7. Test automatic update from the previous two-executable layout.
8. Remove the old App, Core, and CLI projects only after the unified release passes regression checks.

Rollback before removal of the old projects is a normal source revert. After release, rollback uses the updater's retained directory backup or the previous GitHub release.
