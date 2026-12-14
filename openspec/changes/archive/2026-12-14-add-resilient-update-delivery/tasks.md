# Tasks

> **Reconciliation (2026-12-12):** Superseded by `simplify-update-delivery`. The historical checked items remain evidence of the abandoned design; final validation is covered by the GitHub-only SHA-256 flow. No mirror, proxy or signed-manifest work remains.

## 1. Source Configuration and Compatibility

- [x] 1.1 Add typed update source, source kind, source policy, priority, probe URL, and enabled-state models; verify unit tests cover `Auto`, `GitHub only`, and `Mirror preferred` ordering.
- [x] 1.2 Parse and merge the existing `PSF_UPDATE_MIRROR` value, the new multiple-mirror configuration, and the built-in GitHub source without duplicating a source; verify compatibility tests cover legacy-only, new-only, both, and conflicting values.
- [x] 1.3 Add sanitized source display names and URL logging that removes credentials and query secrets; verify tests confirm tokens and full signed URLs are absent from logs.

## 2. Trusted Release Metadata

- [x] 2.1 Define the `latest.json` release manifest schema, repository/version binding, asset size/hash fields, expiration policy, and product ECDSA public keys; verify schema fixtures reject missing, oversized, and unknown fields.
- [x] 2.2 Implement GitHub release metadata conversion into a trusted release record while preserving current version parsing, asset selection, SHA-256 digest, and release notes behavior; verify existing update release tests remain green.
- [x] 2.3 Implement signed-manifest fallback when GitHub API access fails; verify tests reject tampered payloads, wrong repository, wrong key, unsupported version, stale manifest, and invalid signatures.
- [x] 2.4 Update release automation to generate and sign `latest.json` and publish the canonical SHA-256 metadata alongside the release ZIP; verify the release artifact contains the manifest, signature, ZIP, and checksum metadata.

## 3. Mirror Probing and Selection

- [x] 3.1 Expand candidate URL templates for GitHub and user-configured mirror sources using tag, asset name, and canonical URL placeholders; verify tests cover user mirrors, proxy-style mirrors, missing placeholders, and malformed URLs.
- [x] 3.2 Implement bounded lightweight probes using byte-range or HEAD fallback, parallel probe limits, probe timeout, and short-lived positive/negative health caching; verify tests cover fast, slow, redirecting, unsupported-range, HTTP-error, and offline sources.
- [x] 3.3 Implement source ordering for each policy and bounded download fallback on transport, HTTP, and timeout failures; verify tests cover GitHub success, mirror success, primary failure, all-source failure, and the maximum-attempt limit.
- [x] 3.4 Implement readiness/manual-download behavior when every probe or download path fails; verify UI and CLI tests show the canonical GitHub Releases URL without claiming the application is broken.

## 4. Trusted Integrity Verification

- [x] 4.1 Require a trusted SHA-256 from GitHub metadata or the signed manifest and reject packages whose digest is missing, malformed, truncated, or mismatched; verify tests delete rejected artifacts and record a stable failure category.
- [x] 4.2 Remove the Authenticode and publisher-certificate requirement from the updater, UI/CLI messages, and tests; verify an unsigned executable is accepted when its ZIP and trusted metadata match, while missing or invalid trusted hashes are still rejected.
- [x] 4.3 Remove certificate, PFX, publisher-identity, WinTrust, and code-signing helper dependencies from the release workflow and documentation; verify a tagged release requires only repository signing credentials and no `PSF_CODESIGN_*` secrets or user certificate installation.
- [x] 4.4 Apply a maximum download size and maximum extracted file count/total size before installing; verify tests reject over-limit HTTP content and ZIP bombs without touching the existing product directory.
- [x] 4.5 Keep the existing validated staging root, directory swap, rollback, legacy CLI migration, and partial-restart behavior unchanged; verify updater regression tests pass with a mirrored and a GitHub source.

## 5. User and Operator Experience

- [x] 5.1 Add Settings controls for source policy and custom mirror list, including a visible effective source order and reset-to-default action; verify UI state round-trips through restart and invalid URLs are rejected.
- [x] 5.2 Add `update` and `update --stage` options for the source policy and optional custom mirror list; verify help output, exit codes, and machine-readable source-attempt summaries.
- [x] 5.3 Show and log selected source, probe latency, fallback attempts, integrity result, and failure category during update checks and downloads; verify no secret values are emitted.
- [x] 5.4 Update README, testing documentation, and update troubleshooting with the GitHub-only default policy, custom mirror configuration, manual fallback, and the rule that public proxies are opt-in.

## 6. No Production Mirror Deployment

- [x] 6.1 Confirm the built-in default source list contains only the canonical GitHub Release source when no user mirror is configured; verify configuration and integration tests show no production mirror or third-party proxy request.
- [x] 6.2 Inspect source configuration, packaging, workflows, documentation, and secret references; verify there is no project-owned mirror domain, mirror upload credential, required mirror publication job, or production mirror deployment dependency.
- [x] 6.3 Confirm user mirrors and public GitHub acceleration proxies remain explicit opt-in in Settings, CLI, and environment configuration; verify tests cover no-contact defaults and opt-in/opt-out behavior.
- [x] 6.4 Document that the project does not operate, fund, monitor, or guarantee production mirrors; verify README, testing, troubleshooting, and release documentation consistently identify GitHub as canonical and manual recovery source.

## 7. End-to-End Validation

- [x] 7.1 Add integration tests for `Auto`, `GitHub only`, and `Mirror preferred` using deterministic local HTTP fixtures; verify source ordering and selected-source logging.
- [x] 7.2 Add failure matrices for GitHub rate limit, blocked GitHub API, misleading manifest, invalid manifest signature, slow mirror, 403/404/5xx, connection reset, hash mismatch, and all-source failure; verify an unsigned executable with trusted metadata is accepted and no unsafe package reaches the replacement stage.
- [x] 7.3 Run packaged update smoke tests in the framework-dependent build with a simulated slow GitHub and two loopback test mirrors representing user configuration; verify download, trusted SHA-256, signed-manifest validation, certificate-free installation, restart, backup, and rollback behavior.
- [x] 7.4 Superseded by `simplify-update-delivery`: the final release contains canonical GitHub metadata, `SHA256SUMS.txt` and the unified ZIP; signed manifest assets are intentionally not required. Version 1.7.0 and changelog were updated.

## Workflow follow-up

- Review and approve the implementation diff before publishing a release.
- Archive the change after GitHub release publication, no-production-mirror verification, and final release validation are complete.
