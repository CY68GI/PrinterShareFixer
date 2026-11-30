# application-entrypoint Specification

## Purpose

Provides one Windows executable that deterministically selects update, command-line, or graphical operation while preserving the existing repair workflows and automation behavior.

## Requirements

### Requirement: Graphical mode is the default
The primary executable SHALL open the WinUI application when it is launched without command-line arguments.

#### Scenario: User double-clicks the executable
- **WHEN** the executable starts without arguments
- **THEN** the WinUI application opens without requiring the user to choose an operation mode

### Requirement: Command-line mode does not open the graphical interface
The primary executable SHALL execute recognized CLI commands without creating or activating a WinUI window.

#### Scenario: User runs a repair command
- **WHEN** the executable is started with `run`, `detect`, `plan`, `diag`, `version`, `update`, or `help`
- **THEN** the requested command executes and the WinUI window is not created

### Requirement: Update mode has highest dispatch priority
The primary executable SHALL recognize the internal update invocation before CLI or GUI dispatch and SHALL not load the graphical interface in that mode.

#### Scenario: Updater starts a staged update
- **WHEN** the executable receives a valid internal update request
- **THEN** it performs the update workflow without starting WinUI or interpreting the request as a public CLI command

### Requirement: CLI output is visible in the invoking console
When invoked from an existing console, the primary executable SHALL write command output and errors to that console and SHALL return a deterministic process exit code.

#### Scenario: Successful detection from PowerShell
- **WHEN** the user runs a valid detection command from PowerShell
- **THEN** the report appears in the current PowerShell session and the process exits with code `0`

#### Scenario: Invalid CLI input
- **WHEN** the user supplies an unknown command or invalid required arguments
- **THEN** a readable error appears in the console and the process exits with a non-zero code

### Requirement: CLI cancellation is supported
The unified entrypoint SHALL propagate console cancellation to long-running command operations and SHALL terminate child processes that are no longer needed.

#### Scenario: User presses Ctrl+C during a repair
- **WHEN** a repair command is running and the user presses Ctrl+C
- **THEN** the operation stops, the cancellation is reported, and the process exits with a non-zero cancellation code

### Requirement: Command-line mode does not require administrator elevation
The primary executable SHALL run as `asInvoker` and SHALL execute read-only and informational CLI commands without requesting administrator elevation.

#### Scenario: Standard user runs help
- **WHEN** a standard user starts `PrinterShareFixer.exe help`, `version`, `detect`, `plan`, or `diag`
- **THEN** the command runs without a UAC prompt unless that specific command later performs an operation that explicitly requires elevation

### Requirement: GUI elevation is requested on demand
The graphical interface SHALL remain usable while unelevated, SHALL explain that repairs require administrator rights, and SHALL offer a user-initiated administrator restart before destructive repair actions.

#### Scenario: Unelevated user starts a repair
- **WHEN** the user clicks a repair action without administrator rights
- **THEN** the application offers to restart elevated and does not begin service, firewall, or registry changes until an elevated instance starts

#### Scenario: User cancels UAC
- **WHEN** the user cancels the administrator prompt
- **THEN** the current unelevated application remains open and shows a clear explanation without entering a restart loop

### Requirement: Existing psfix invocation remains available in the portable package
The portable package SHALL include a compatibility launcher that forwards all arguments and exit codes to the primary executable.

#### Scenario: Existing automation invokes psfix
- **WHEN** a user or script invokes `psfix` with an existing command
- **THEN** the same command is executed through the primary executable and the original exit code is preserved
