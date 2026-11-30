# Unified Product Baseline

Recorded before consolidating the App, Core, and CLI projects.

## Build Baseline

Command:

```powershell
dotnet build PrinterShareFixer.sln -c Release
```

Result before the consolidation: successful with zero warnings and zero errors. The build produced:

```text
PrinterShareFixer.Core.dll
psfix.exe / psfix.dll
PrinterShareFixer.exe / PrinterShareFixer.dll
```

## GUI Startup Baseline

Launching `PrinterShareFixer.exe` without arguments reaches the custom WinUI entrypoint. It first checks for the internal updater arguments, initializes WinRT, starts the WinUI application, creates `MainWindow`, centers it in the display work area, disables always-on-top, and selects the repair page by default.

## CLI Baseline

Executable used:

```text
build\bin\PrinterShareFixer.Cli\Release\net10.0-windows10.0.19041.0\win-x64\psfix.exe
```

| Command | Observed behavior | Exit code |
| --- | --- | --- |
| `help` | Prints the Chinese command help beginning with `打印机共享修复工具 - 命令行版` | `0` |
| `version` | Prints `打印机共享修复工具  v1.5.0` followed by all release notes | `0` |
| `plan win10-provider` | Prints the numbered provider repair plan | `0` |
| `run win10-provider` | Prints the same plan in preview mode because `--yes` is absent | `0` |
| `unknown-baseline` | Prints `未知命令：unknown-baseline` and the help text | `1` |

The command implementation also uses exit code `2` when a confirmed repair completes with failed steps. Unexpected command exceptions return `1`.

## Package Layout Baseline

The existing `release` directory contains:

```text
PrinterShareFixer-win-x64-requires-dotnet/
psfix-cli-win-x64-requires-dotnet/
PrinterShareFixer-1.5.0-win-x64-requires-dotnet.zip
```

The archive wraps both product directories. The unified release must instead produce one product directory with one primary `PrinterShareFixer.exe`, `psfix.cmd`, required DLLs, assets, and runtime guidance, then archive that directory once.
