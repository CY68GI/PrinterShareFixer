# Tasks

> **Reconciliation (2026-12-12):** Superseded by `simplify-update-delivery` for the signed-manifest, ECDSA and mirror validation items. The historical checked items remain for audit; no certificate, signing key or mirror deployment is required.

## 1. Disposable Manifest Signing Identity

- [x] 1.1 Verify the certificate-free update policy with a disposable unsigned candidate EXE; confirm the updater accepts and stages it when the ZIP and ECDSA-signed manifest are trusted, while making no Authenticode, certificate-store, PFX, or `signtool` call.
- [x] 1.2 Create temporary ECDSA P-256 manifest keys and embed only their public identities into the candidate build; verify signed `latest.json` validation succeeds and private-key files are absent from the release tree.
- [x] 1.3 Document the certificate-free staging workflow and explicitly prohibit production ECDSA private keys in local/CI test logs; verify cleanup leaves no manifest private key material and the documented release process requires no certificate installation.

## 2. Packaged Update Process Tests

- [x] 2.1 Build disposable old/new framework-dependent product directories and serve a ZIP containing an unsigned EXE and ECDSA-signed manifest through a slow GitHub fixture plus two loopback mirrors representing user configuration; verify source selection/fallback and SHA-256 before replacement without contacting a production mirror or installing a certificate.
- [x] 2.2 Launch the real updater process against the disposable target and verify successful directory replacement, `.old-*` backup creation, and relaunch from the new product.
- [x] 2.3 Inject a staging/switch failure and verify the original directory is restored unchanged; record the backup/rollback evidence in the validation document.
- [x] 2.4 Simulate installed-but-relaunch-failed behavior and verify files remain upgraded while the process returns `UpdateApplier.RestartFailedExitCode`; update the runbook if actual behavior differs.

## 3. Candidate Release Verification

- [x] 3.1 Build a versioned candidate unified ZIP and generate the ECDSA-signed manifest, signature and exact checksum set; verify the release checker rejects missing, invalid, wrong-key and expired manifest signatures plus missing, duplicate and mismatched checksum fixtures, while not requiring a signed EXE.
- [x] 3.2 Superseded by `simplify-update-delivery`: public GitHub Release verification covers the unified ZIP, `SHA256SUMS.txt`, size, SHA-256 and GitHub's native ZIP digest; signed manifest and mirror assets are intentionally absent.
- [x] 3.3 Superseded by `simplify-update-delivery`: version 1.7.0, CHANGELOG, README, release notes and validation documentation were updated; generated changelog matches embedded notes.
- [x] 3.4 Superseded by `simplify-update-delivery`: non-GUI, architecture, embedded-script, release checksum/artifact and GUI package checks passed; no Authenticode, PFX, publisher identity, certificate or `PSF_CODESIGN_*` gate is required.

## 4. Parent Change Closeout

- [x] 4.1 Superseded by `simplify-update-delivery`: the parent and child plans now point to the GitHub-only/no-signature decision and retain no project-owned mirror or certificate requirement.
- [x] 4.2 Superseded by `simplify-update-delivery`: OpenSpec validation and the implementation summary are covered by the simplification change; signed-release validation is intentionally not a release gate.

## Workflow follow-up

- Review and archive this final validation change independently after all tracked tasks pass.
- Sync the parent `update-delivery` specification and archive `add-resilient-update-delivery` only after this change is archived and the final release evidence is accepted.
