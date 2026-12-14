# Tasks

## 1. Remove Acceleration and Mirror Support

- [x] 1.1 Remove update source policy, mirror/public-proxy models, probe/order/fallback coordination and all environment-variable source overrides; verify empty configuration performs no source selection and only GitHub release code remains.
- [x] 1.2 Remove update-source controls and policy/mirror arguments from Settings, CLI, diagnostics and persisted preferences; verify an existing `update-preferences.json` containing obsolete mirror settings is ignored or safely reset without affecting unrelated data.
- [x] 1.3 Add regression tests proving update checks contain only the canonical GitHub asset URL and never probe, resolve or download a mirror/proxy, including when legacy `PSF_UPDATE_MIRROR`/`PSF_UPDATE_MIRRORS` variables are present.
- [x] 1.4 Update README and troubleshooting to remove mirror/proxy acceleration, source-policy, fallback and custom-source instructions; verify no user-facing documentation presents those features as supported.

## 2. Remove Update Signatures and Keys

- [x] 2.1 Remove signed-manifest parsing/verification, update public-key registry/assets, detached signatures, signed-release metadata and signature-specific failure categories; verify source and tests contain no update ECDSA, `latest.json.sig` or `PSF_UPDATE_SIGNING_*` dependency.
- [x] 2.2 Remove update-signing manifest/public-key tools, release artifact signature checks and workflow secrets; verify a tagged build can package and publish the GitHub ZIP without creating or requiring signature assets or Secrets.
- [x] 2.3 Replace signed-manifest fallback tests with GitHub metadata/digest tests covering missing, malformed and mismatched SHA-256 and ensure an unsigned EXE matching trusted GitHub metadata can stage.
- [x] 2.4 Update release and update-security documentation to state that GitHub repository/TLS security is the chosen trust boundary, no release signature exists, and a compromised repository can publish different code.

## 3. Preserve the Safe Update Pipeline

- [x] 3.1 Keep and verify maximum download/extraction limits, safe ZIP paths, required product-file checks, staging-root validation and target-directory safeguards; run resource-limit and traversal tests.
- [x] 3.2 Keep and verify directory replacement, `.old-*` backup, rollback after switch failure and `UpdateApplier.RestartFailedExitCode`; run real-process and applier regression tests.
- [x] 3.3 Verify GitHub metadata failure, missing digest, download failure, hash mismatch and offline behavior preserve the application, expose a concise error and offer the canonical GitHub Release manual-download URL.

## 4. SMB Signing Non-Regression

- [x] 4.1 Run printer-sharing repair, profile, detection and diagnostic tests that cover SMB `RequireSecuritySignature`, SMB-signing compatibility options and generated diagnostic output; verify results are unchanged.
- [x] 4.2 Add or strengthen a repository check proving update-signature cleanup does not reference, delete or rename SMB-signing models, UI options, registry settings or repair steps.

## 5. Release, Documentation, and Superseded Plans

- [x] 5.1 Bump the application version and update embedded release notes, CHANGELOG and README with GitHub-only/no-signature behavior and the accepted SmartScreen/unknown-publisher limitation.
- [x] 5.2 Run the complete non-GUI suite, architecture check, embedded-script check, package checks and release-checksum self-tests; verify no update-signing or mirror dependencies remain.
- [x] 5.3 Reconcile `add-resilient-update-delivery` and `validate-final-update-release`: mark obsolete tasks or archive them without applying superseded mirror/signature requirements only after this simplified behavior has evidence.
- [x] 5.4 Run `openspec validate --all --json` and prepare a concise implementation summary showing the final update flow and confirming SMB signing remains intact.

## Workflow follow-up

- Review the implementation diff before publication.
- After all tracked work passes, archive this change and then close the superseded update-delivery plans according to their approved status.
- Do not add update mirrors, proxies, certificates, signing keys, signature manifests or signing Secrets to future plans unless the user explicitly reverses this decision.
