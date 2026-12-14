# update-delivery Specification

## Purpose

Defines a deliberately small, personal-project updater that downloads only from GitHub Releases, verifies SHA-256 from GitHub metadata, preserves rollback, and requires no update mirrors, proxies, certificates, signing keys or cryptographic signatures.

## Requirements

### Requirement: GitHub Releases is the only automatic update source
Automatic update discovery and package download SHALL use the configured public GitHub repository only. The updater SHALL NOT contact user mirrors, public GitHub proxies or other acceleration endpoints.

#### Scenario: Default update check
- **WHEN** the user checks for updates
- **THEN** the updater contacts GitHub Release metadata and GitHub-hosted assets only

#### Scenario: Legacy mirror settings exist
- **WHEN** mirror settings or mirror environment variables remain on the computer
- **THEN** the updater ignores them and does not expose or use a source policy

### Requirement: GitHub asset SHA-256 is mandatory
The updater SHALL accept an update package only when GitHub release metadata provides a well-formed SHA-256 and the downloaded ZIP hash matches it. A missing, malformed, truncated or mismatched digest SHALL reject the package.

#### Scenario: Trusted GitHub digest matches
- **WHEN** the downloaded ZIP bytes match GitHub asset metadata
- **THEN** the updater proceeds to safe extraction and staging

#### Scenario: Digest validation fails
- **WHEN** GitHub metadata omits a valid digest or the ZIP bytes differ
- **THEN** the updater deletes the rejected artifact and does not replace the application

### Requirement: Update signatures are not required
The application and release workflow SHALL NOT require or install Authenticode, code-signing certificates, ECDSA update keys, signed manifests, detached update signatures or update-signing Secrets.

#### Scenario: Unsigned package with matching SHA-256
- **WHEN** the ZIP contains an unsigned application and its bytes match GitHub SHA-256 metadata
- **THEN** the updater may stage and install the update

#### Scenario: Release has no signature metadata
- **WHEN** a GitHub Release contains only the unified ZIP and ordinary release metadata
- **THEN** the supported update workflow still operates without signature files or public-key configuration

### Requirement: Automatic update has no mirror fallback
When GitHub metadata, GitHub asset download or SHA-256 validation fails, the updater SHALL stop automatic installation and offer the canonical GitHub Release page for manual download. It SHALL NOT substitute an untrusted mirror-provided hash or metadata record.

#### Scenario: GitHub update path fails
- **WHEN** GitHub metadata or the package cannot be obtained or validated
- **THEN** the application remains usable and presents the canonical manual-download option

### Requirement: Update validation and rollback remain mandatory
The updater SHALL preserve bounded download size, safe ZIP extraction, product-layout validation, staging-root validation, backup, rollback and readable restart-failure behavior. Removing signatures SHALL NOT weaken these operational checks.

#### Scenario: Package layout or hash is unsafe
- **WHEN** staging detects an invalid product layout, unsafe archive or failed integrity check
- **THEN** the current product directory remains unchanged

#### Scenario: Replacement cannot complete
- **WHEN** switching to the new directory fails
- **THEN** the retained backup restores the original product directory

### Requirement: Manual update remains available
The graphical interface and CLI SHALL provide the canonical GitHub Releases page whenever automatic update is unavailable, and SHALL not claim that update infrastructure has failed permanently.

#### Scenario: Offline or blocked GitHub access
- **WHEN** automatic update cannot reach GitHub
- **THEN** users can open the GitHub Releases page and install the unified ZIP manually

### Requirement: SMB signing repair remains independent
This change SHALL NOT remove or disable the existing SMB-signing diagnostics, preferences or compatibility repair behavior used for printer sharing.

#### Scenario: Existing SMB signing option is used
- **WHEN** a user runs the existing printer-sharing repair or diagnostics with SMB-signing compatibility enabled
- **THEN** that behavior remains available and is not treated as an application-update signature feature
