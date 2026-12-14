# Proposal

## Why

The project now has a public Gitee mirror repository. Users in mainland China can experience slow or blocked GitHub asset downloads even when GitHub release metadata remains reachable. The updater can improve availability without changing its trust model by keeping GitHub as the sole authority for release version and SHA-256 while using Gitee only as an alternate ZIP transport.

## What Changes

- Keep GitHub Releases as the authoritative source for release identity, asset name, release notes, manual reference, and SHA-256.
- Discover a matching Gitee Release by exact tag and asset name through the Gitee public API; never trust Gitee version or hash metadata as authority.
- Prefer the transport endpoint with the lowest successful bounded reachability/latency probe between the GitHub asset URL and the matching Gitee asset URL.
- Allow one safe transport fallback when the selected endpoint cannot deliver a ZIP; every downloaded byte must still match the GitHub-provided SHA-256.
- If GitHub metadata is unavailable, do not perform an automatic update; expose both GitHub and Gitee Release pages for manual download.
- Publish the same unified ZIP and `SHA256SUMS.txt` to both GitHub and Gitee Releases for each version tag. Gitee publication uses a release credential, not an update signing key.
- Preserve existing safe extraction, resource limits, staging validation, backup, rollback, and restart-failure behavior.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `update-delivery`: Allow Gitee as a transport-only download route selected by measured network reachability, while GitHub remains the sole metadata and SHA-256 authority.
- `portable-release`: Require the unified release artifact to be published consistently to GitHub and Gitee, with the same version, filename, bytes, and checksum metadata.

## Impact

- Update checking and download routing in Core, including a Gitee Release locator and bounded endpoint probes.
- Asset URL validation and redirect handling for both GitHub and Gitee download hosts.
- GitHub Actions release publication and Gitee API release/attachment upload credentials.
- User-visible download status, manual Release links, CLI output, diagnostics, and tests.
- Release documentation and tag/push procedures for both remotes.

Assumptions for this change:

- Gitee's public API can resolve a Release by tag and expose an anonymous `browser_download_url` for the matching attachment.
- A Gitee release credential is configured as a repository secret for automated publication; it is separate from update trust and does not reintroduce update signatures.
- GitHub metadata remains reachable for automatic discovery; Gitee-only metadata is out of scope.
