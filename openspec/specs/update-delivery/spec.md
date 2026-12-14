# update-delivery Specification

## Purpose

Defines a deliberately small, personal-project updater that downloads only from GitHub Releases, verifies SHA-256 from GitHub metadata, preserves rollback, and requires no update mirrors, proxies, certificates, signing keys or cryptographic signatures.

## Requirements

### Requirement: GitHub Releases is the only automatic update source
GitHub Releases SHALL remain the only authoritative source for automatic update discovery, version identity, asset name, release notes and SHA-256. Gitee Release pages MAY provide only alternate transport URLs for the same asset; they SHALL NOT define a candidate version or trusted digest.

#### Scenario: Default update check
- **WHEN** the user checks for updates
- **THEN** the updater obtains release metadata from GitHub and may obtain a transport URL for the matching Gitee attachment

#### Scenario: Legacy mirror settings exist
- **WHEN** mirror settings or mirror environment variables remain on the computer
- **THEN** the updater ignores them and does not expose or use a user-defined source policy

#### Scenario: Gitee metadata disagrees
- **WHEN** Gitee reports a different tag, filename or digest from the GitHub Release metadata
- **THEN** the updater rejects or ignores that Gitee candidate and does not change the GitHub-defined release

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
The updater SHALL permit at most one bounded fallback between the matching GitHub asset and Gitee attachment for the same GitHub release. It SHALL NOT contact arbitrary mirrors or proxies, and both transport endpoints SHALL verify the downloaded ZIP against the SHA-256 supplied by GitHub.

#### Scenario: Selected transport becomes unavailable
- **WHEN** the selected GitHub or Gitee transport fails after metadata discovery
- **THEN** the updater may try the other matching transport once and reports each attempt

#### Scenario: Both transport endpoints fail
- **WHEN** neither matching transport yields bytes matching the GitHub SHA-256
- **THEN** the updater stops automatic installation, deletes rejected artifacts, and offers manual Release pages

#### Scenario: GitHub update path fails
- **WHEN** GitHub metadata or the package cannot be obtained or validated
- **THEN** the application remains usable and presents the canonical manual-download option

#### Scenario: Gitee bytes do not match
- **WHEN** a Gitee download completes but its SHA-256 differs from the GitHub digest
- **THEN** the updater deletes the Gitee artifact and never installs it

### Requirement: Update validation and rollback remain mandatory
The updater SHALL preserve bounded download size, safe ZIP extraction, product-layout validation, staging-root validation, backup, rollback and readable restart-failure behavior. Removing signatures SHALL NOT weaken these operational checks.

#### Scenario: Package layout or hash is unsafe
- **WHEN** staging detects an invalid product layout, unsafe archive or failed integrity check
- **THEN** the current product directory remains unchanged

#### Scenario: Replacement cannot complete
- **WHEN** switching to the new directory fails
- **THEN** the retained backup restores the original product directory

### Requirement: Manual update remains available
The graphical interface and CLI SHALL provide the canonical GitHub Releases page and the matching Gitee Releases page whenever automatic update is unavailable, and SHALL not claim that update infrastructure has failed permanently.

#### Scenario: Offline or blocked GitHub metadata access
- **WHEN** the updater cannot obtain authoritative GitHub release metadata
- **THEN** users can open either Release page and install the unified ZIP manually

#### Scenario: Offline or blocked GitHub access
- **WHEN** automatic update cannot reach GitHub
- **THEN** users can open the GitHub Releases page and install the unified ZIP manually

### Requirement: Gitee Release is a transport-only locator
The updater SHALL locate a Gitee attachment by exact tag and asset name through the public Gitee API and SHALL use its download URL only as a transport. Gitee-provided version, digest, size and other metadata SHALL NOT become the trust root.

#### Scenario: Matching Gitee attachment exists
- **WHEN** the Gitee Release has the same tag and asset name as the GitHub Release
- **THEN** the updater may use that public attachment URL as a download candidate

#### Scenario: Matching Gitee attachment is missing
- **WHEN** the Gitee Release is absent or does not contain the matching asset name
- **THEN** the updater ignores Gitee and continues with the GitHub transport

#### Scenario: Gitee metadata is unavailable
- **WHEN** the Gitee API cannot be reached or returns malformed data
- **THEN** automatic update continues through GitHub without treating the Gitee service as authoritative

### Requirement: Transport selection uses observed network behavior
After GitHub discovers an update, the updater SHALL probe the matching GitHub and Gitee asset endpoints with a bounded timeout and select a reachable endpoint using measured latency. It SHALL NOT use IP geolocation, Windows region, locale or time zone as the sole routing signal.

#### Scenario: Gitee is faster
- **WHEN** both matching endpoints are reachable and Gitee has lower successful probe latency
- **THEN** the updater selects Gitee for the ZIP download

#### Scenario: GitHub is faster
- **WHEN** both matching endpoints are reachable and GitHub has lower successful probe latency
- **THEN** the updater selects GitHub for the ZIP download

#### Scenario: One endpoint times out
- **WHEN** one probe times out or fails and the other probe succeeds within the bound
- **THEN** the updater selects the successful endpoint without treating the slow endpoint as a trust source

### Requirement: SMB signing repair remains independent
This change SHALL NOT remove or disable the existing SMB-signing diagnostics, preferences or compatibility repair behavior used for printer sharing.

#### Scenario: Existing SMB signing option is used
- **WHEN** a user runs the existing printer-sharing repair or diagnostics with SMB-signing compatibility enabled
- **THEN** that behavior remains available and is not treated as an application-update signature feature
