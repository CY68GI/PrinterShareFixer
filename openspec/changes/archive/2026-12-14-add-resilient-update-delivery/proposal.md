# Proposal

> **Superseded:** The mirror, proxy, source-policy and signed-manifest portions of this proposal are superseded by `simplify-update-delivery` (2026-12-12). Keep this record for history only; do not implement those requirements without an explicit product decision reversal.

## Why

The updater depends on GitHub API and GitHub-hosted release downloads. Some users may still prefer their own compatible mirror, but the project does not want to operate or require production mirror infrastructure. The updater therefore needs trusted metadata, optional user-configured sources, bounded fallback and observable diagnostics without promising an official acceleration network.

## What Changes

- Keep GitHub Releases as the canonical release and metadata source.
- Keep GitHub as the default source and allow users to add compatible mirrors through Settings or supported environment variables.
- Support automatic source selection among configured candidates by lightweight health/latency probes, with bounded timeouts and failover when a user mirror is slow or unavailable.
- Preserve the existing canonical GitHub download as the primary source and as a manual fallback.
- Keep the current single-mirror environment variable compatible while adding a configurable multiple-mirror setting.
- Allow the user to choose `Auto`, `GitHub only`, or `Mirror preferred` in Settings.
- Record the selected source, fallback attempts, latency, and errors in update logs and user-facing status.
- Require trusted release metadata and SHA-256 validation for every downloaded update; a mirror cannot waive integrity checks.
- Keep update authenticity rooted in canonical GitHub metadata or an ECDSA-signed release manifest plus trusted SHA-256; do not require Authenticode code-signing certificates or certificate trust.
- Support a signed release manifest as a trusted fallback when GitHub API metadata is unavailable.
- Do not ship or require project-operated production mirrors or public GitHub proxy services as defaults; all third-party proxies remain opt-in compatibility endpoints.
- Document user mirror configuration and failure recovery without assigning mirror deployment or uptime obligations to the project.

## Capabilities

### New Capabilities

- `update-delivery`: Defines release metadata trust, multiple download sources, automatic fallback, user source selection, integrity verification, and update diagnostics.

### Modified Capabilities

None. Existing portable-release behavior remains valid; this capability adds resilient delivery behavior around it.

## Impact

- Update discovery, asset selection, download, staging, and restart flows in Core.
- Settings UI and CLI `update` / `update --stage` output.
- Release metadata and optional user-provided mirror configuration.
- GitHub Actions release artifacts and optional signed manifest publication.
- Tests for source selection, fallback, timeout, hash mismatch, manifest-signature failure, certificate-free installation, and offline behavior.
- Documentation for user-configured mirror ownership, privacy, availability, and manual recovery.
