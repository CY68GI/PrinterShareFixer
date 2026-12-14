# Spec Delta

## ADDED Requirements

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
