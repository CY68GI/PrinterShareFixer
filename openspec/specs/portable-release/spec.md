# portable-release Specification

## Purpose

Defines a portable Windows distribution with one primary executable and one downloadable archive while preserving runtime guidance and automatic-update compatibility.

## Requirements

### Requirement: One primary executable is shipped
The portable product directory SHALL contain exactly one primary application executable named `PrinterShareFixer.exe`.

#### Scenario: User inspects the extracted product
- **WHEN** the portable archive is extracted
- **THEN** the product contains one primary executable and no separately published `psfix.exe`

### Requirement: One portable archive contains the complete product
The release process SHALL produce one zip archive for the application and command-line product rather than separate App and CLI archives.

#### Scenario: Maintainer builds a release
- **WHEN** the portable release build completes
- **THEN** the release output contains one versioned product zip whose extracted layout can run both GUI and CLI modes

### Requirement: Supporting files remain part of the product directory
The portable release MAY contain required DLLs, assets, documentation, and the compatibility launcher, but these files SHALL NOT constitute a second independently published product.

#### Scenario: User needs the runtime guide
- **WHEN** the user extracts the archive
- **THEN** the runtime instructions and compatibility launcher are available alongside the primary executable

### Requirement: Framework-dependent runtime guidance is preserved
The framework-dependent archive SHALL continue to explain that the .NET 10 runtime is required and SHALL provide a direct way to reach the official download page.

#### Scenario: Required runtime is missing
- **WHEN** a user starts the framework-dependent package on a computer without the required runtime
- **THEN** the package provides clear Chinese guidance and a link to install the correct x64 runtime

### Requirement: Automatic update uses the unified package
The update workflow SHALL select and stage the unified portable package without requiring a separate CLI asset.

#### Scenario: Existing user updates to the unified release
- **WHEN** a user of the previous two-executable release chooses to update
- **THEN** the updater installs the unified package, preserves rollback behavior, and restarts the primary executable

### Requirement: Previous CLI folders are removed during directory replacement
An automatic update from the previous layout SHALL not leave an obsolete `psfix-cli` directory inside the active product directory.

#### Scenario: Migration from the old package
- **WHEN** the unified package replaces a directory that contains the old App and CLI folders
- **THEN** the active directory matches the unified release layout and the previous layout is retained only as the normal update backup

### Requirement: Updater only replaces a validated product directory
The internal update workflow SHALL validate that the staged package comes from the application update staging root and that the target contains the existing product executable and runtime files before moving or replacing any directory.

#### Scenario: Arbitrary writable directory is supplied
- **WHEN** the internal update command targets a directory that is not an existing PrinterShareFixer product installation
- **THEN** the updater rejects the request without renaming, deleting, or replacing that directory

#### Scenario: Valid staged update is supplied
- **WHEN** the staged package is under the application update staging root and the target contains the existing product files
- **THEN** the updater may proceed with the rollback-capable directory replacement

### Requirement: Restart failure is reported as partial success
The updater SHALL distinguish successful file installation from a failed process restart and SHALL retain the installed version and backup when only the restart fails.

#### Scenario: New version installs but cannot restart
- **WHEN** the directory replacement succeeds but starting the new executable fails
- **THEN** the updater reports that the update was installed but must be started manually, returns a distinct non-success result, and does not claim the original directory is intact

### Requirement: Release publication mirrors the unified artifact
Tagged release publication SHALL publish the same unified ZIP and `SHA256SUMS.txt` to both GitHub Releases and Gitee Releases. The tag, filename and bytes SHALL match across both platforms, and a Gitee publication credential SHALL NOT introduce an update signing key or change the application trust model.

#### Scenario: Tagged release succeeds
- **WHEN** a `v*` release passes the existing build, package, checksum and version checks
- **THEN** both GitHub and Gitee have the same tag, ZIP filename, ZIP SHA-256 and `SHA256SUMS.txt`

#### Scenario: Gitee publication fails
- **WHEN** the Gitee Release or matching attachment cannot be created or verified
- **THEN** the release process reports the incomplete platform publication and does not claim a two-platform release is ready

#### Scenario: Gitee asset differs
- **WHEN** the Gitee attachment filename, size or SHA-256 differs from the validated GitHub artifact
- **THEN** the release verification fails and the differing Gitee asset is not treated as a valid mirror
