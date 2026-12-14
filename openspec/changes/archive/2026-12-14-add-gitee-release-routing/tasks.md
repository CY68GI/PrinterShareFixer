# Tasks

## 1. Transport Contract and Gitee Locator

- [x] 1.1 Add a provider-aware release transport model while preserving GitHub as the authoritative metadata/hash source; verify unit tests show GitHub-only releases behave as before and optional Gitee candidates cannot replace version or SHA-256.
- [x] 1.2 Implement a Gitee Release locator using the public exact-tag API and exact asset-name matching; verify fixture tests accept a matching attachment and reject missing releases, wrong tags, wrong filenames, malformed JSON and extra/untrusted metadata.
- [x] 1.3 Add provider-specific download URL and redirect validation for GitHub and Gitee-controlled hosts, failing closed on missing or untrusted redirect destinations; verify tests cover canonical URLs, trusted redirects, untrusted hosts, downgrade attempts and excessive redirects.
- [x] 1.4 Add provider and probe information to update diagnostics while sanitizing URLs; verify GUI/CLI-facing tests show GitHub/Gitee attempts, selection reason, latency and integrity result without query secrets.

## 2. Network Probing and Safe Download Routing

- [x] 2.1 Implement bounded concurrent reachability probes for the matching GitHub and Gitee download endpoints without downloading the full asset; verify tests cover Gitee faster, GitHub faster, one timeout/failure, both failures, malformed range responses and cancellation.
- [x] 2.2 Implement deterministic transport ordering and at most one fallback between the matching endpoints; verify tests prove the fallback reuses the original GitHub SHA-256, never accepts an arbitrary URL and stops after two attempts.
- [x] 2.3 Wire the selected transport into GUI and CLI update flows, preserving safe extraction, resource limits, staging validation, backup, rollback and restart behavior; verify download tests cover successful Gitee staging, Gitee hash mismatch followed by safe GitHub retry, and both endpoints failing with manual guidance.
- [x] 2.4 Update README, update troubleshooting and testing documentation to explain latency-based routing, GitHub-only metadata authority, one-attempt fallback and unavailable-Gitee behavior; verify documented commands match the implemented diagnostics and no IP/region detection is claimed.

## 3. Gitee Release Publication and Versioning

- [x] 3.1 Add idempotent Gitee Release publication tooling using the documented create/update, attachment upload and attachment-list APIs; verify dry-run fixtures create a missing release, update an existing release, remove stale expected attachments and fail closed on a mismatched tag or filename.
- [x] 3.2 Extend the tag-only release job to publish the already verified ZIP and `SHA256SUMS.txt` to Gitee using `GITEE_ACCESS_TOKEN` as a release credential; verify workflow policy tests keep credentials out of source/logs and ensure the Gitee publication step cannot alter the candidate manifest.
- [x] 3.3 Add post-publication verification for Gitee's public attachment list and anonymous download URL, checking exact tag, filename, size and bytes against the locally validated candidate; verify tests reject missing, stale, oversized and SHA-256-mismatched Gitee assets.
- [x] 3.4 Bump the application version, update AppInfo/CHANGELOG/README and the release guide with Gitee tag push, token setup, retry/recovery and trust-boundary instructions; verify `tools/update-changelog.ps1` reproduces the changelog and the release guide distinguishes release credentials from update-signing keys.

## 4. Integration and Regression

- [x] 4.1 Add deterministic loopback integration tests with GitHub metadata, a matching Gitee Release API response and both asset servers; verify routing selects the faster endpoint, falls back once on transport failure, rejects a Gitee hash mismatch and leaves the installed product untouched when both endpoints fail.
- [x] 4.2 Run the complete non-GUI suite, update integration suite, SMB signing non-regression tests, architecture check, embedded-script check and package/GUI static checks; verify existing printer repair, rollback, restart and resource-limit behavior remains unchanged.
- [x] 4.3 Run `openspec validate --all --json`, release workflow/checksum/artifact self-tests and a final build, then record validation evidence and prepare a concise implementation summary for review.

## Workflow follow-up

- Review the implementation and validation diff before publishing the next tag.
- Push the release tag to both GitHub and Gitee, publish both Releases, and verify the public Gitee attachment before announcing the version.
- Archive this change only after the two-platform release and SMB regression evidence are accepted.
