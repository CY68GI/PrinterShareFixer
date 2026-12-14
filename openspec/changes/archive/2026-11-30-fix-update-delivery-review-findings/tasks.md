# Tasks

## 1. Configuration and Per-user Preferences

- [x] 1.1 Add one shared mirror-template validator that rejects unknown placeholders and `{tag}` without `{asset}`; verify unit tests reject both reviewed examples during settings save and runtime candidate creation.
- [x] 1.2 Move `update-preferences.json` to a stable current-user LocalApplicationData path; verify normal and elevated simulations resolve the same path and add a one-time migration test for legacy settings.
- [x] 1.3 Route Settings, environment merging, and CLI `--mirror` through the shared validator; verify invalid values cannot be saved or produce a successful effective-source preview.
- [x] 1.4 Update update-source documentation with accepted placeholders, migration behavior, and validation errors; verify the documented invalid examples fail as described.

## 2. JSON and Progress Diagnostics

- [x] 2.1 Introduce a single CLI update-result emitter used by parsing, check, download, cancellation, and unexpected-exception paths; verify `update --json` always emits exactly one JSON document for success, failure, and cancellation.
- [x] 2.2 Include source name, probe latency, fallback result, failure category, and integrity result in GUI and human-readable CLI progress; verify tests or a presenter-level test cover each visible field without query secrets.
- [x] 2.3 Update CLI and troubleshooting documentation with JSON failure schemas and displayed diagnostics; verify examples match the emitted field names.

## 3. Mandatory Release Signing and Metadata Validation

- [x] 3.1 Add an explicit required-signing mode to packaging and pass it from tagged GitHub Actions builds; verify a missing PFX or password stops packaging before creating a ZIP.
- [x] 3.2 Verify the packaged primary executable with Authenticode and compare its SPKI SHA-256 to the embedded publisher identity; verify script tests reject unsigned and mismatched-certificate fixtures and accept a matching signed fixture.
- [x] 3.3 Make `SHA256SUMS.txt` validation require an exact expected set of release ZIPs, `latest.json`, and `latest.json.sig`; verify empty, missing, duplicate, unknown, and mismatched-entry fixtures are rejected.
- [x] 3.4 Update release documentation and workflow failure guidance for required signing secrets and signer-fingerprint consistency; verify the documented tag workflow cannot silently publish an unsigned package.

## 4. Integration Verification

- [x] 4.1 Run the full non-GUI test suite, architecture check, embedded-script check, and release-script self-checks; verify all pass and record any environment-only valid-signature test that must remain in the final packaged-release change.

## Workflow follow-up

- Review and approve this sub-change independently.
- Archive this change after all tracked tasks pass; do not archive the parent `add-resilient-update-delivery` change yet.
