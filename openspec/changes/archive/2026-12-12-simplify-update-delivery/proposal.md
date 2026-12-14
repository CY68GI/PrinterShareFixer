# Proposal

## Why

The in-progress update work expanded from a simple GitHub updater into optional mirrors, public acceleration proxies, source policies, signed manifests, public-key management and release Secrets. For this personal project those capabilities add security, maintenance and release complexity without enough practical benefit. The update flow should be reduced to the smallest trustworthy path that still validates downloaded ZIP files and preserves rollback.

## What Changes

- **BREAKING** Remove all GitHub download acceleration and mirror features: custom mirror configuration, public-proxy opt-in, source policies, probing, source ordering and fallback.
- Remove `PSF_UPDATE_MIRROR`, `PSF_UPDATE_MIRRORS`, source-list Settings and related CLI options.
- **BREAKING** Remove every update-related cryptographic signature: ECDSA-signed manifests, `latest.json`, `latest.json.sig`, embedded update public keys, update-signing Secrets, key rotation and signature failure paths.
- Use GitHub Releases as the only automatic update source and the GitHub API asset SHA-256 as the authoritative hash.
- Keep mandatory local SHA-256 verification, safe archive extraction, staging validation, directory replacement, backup, rollback and restart behavior.
- When GitHub update metadata or the package is unavailable, retain the canonical GitHub Release manual-download path.
- Revert update code, tests, release scripts, workflow configuration and documentation to the simplified SHA-256/GitHub-only design.
- Keep `SHA256SUMS.txt` as optional release verification metadata; it is not an authentication signature or a default source of trust.
- Preserve all SMB-signing diagnostics, preferences and compatibility repair behavior; this change only covers application-update signatures and acceleration.
- Supersede the unarchived mirror/signature portions of `add-resilient-update-delivery` and `validate-final-update-release`.

## Capabilities

### New Capabilities

- `update-delivery`: Defines a GitHub-only automatic update flow with trusted GitHub metadata, mandatory SHA-256, safe staging, rollback and manual recovery, without mirrors or cryptographic signatures.

### Modified Capabilities

None. `portable-release` continues to require the unified portable ZIP and rollback-capable update behavior; no separate published artifact or SMB-signing behavior changes.

## Impact

- Update checking, asset selection, download, staging and restart flows in Core.
- Settings update-source controls, CLI update options and update diagnostics.
- Removal of signed-manifest models, ECDSA keys, public-key assets, signing tools, Secrets and related tests.
- GitHub Actions release workflow, package scripts, README, testing, troubleshooting and validation records.
- Printer-sharing repair, diagnostics and SMB-signing options remain unchanged.
