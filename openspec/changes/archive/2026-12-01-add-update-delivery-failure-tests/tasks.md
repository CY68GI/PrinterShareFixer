# Tasks

## 1. Loopback HTTP Fixture

- [x] 1.1 Add a disposable TcpListener-based HTTP fixture with dynamic localhost ports; verify fixture self-tests cover GET, HEAD, Range, redirects, delayed headers, fixed status codes, and forced connection closure.
- [x] 1.2 Add helpers for GitHub metadata, signed manifests, ZIP bytes, temporary staging, accepted Authenticode inspectors, and product-directory sentinels; verify each helper has a smoke test and cleans its temporary resources.

## 2. Policy Integration Matrix

- [x] 2.1 Add full check-and-download integration coverage for `Auto`; verify the selected source follows probe latency, fallback remains bounded, and logs contain the selected sanitized source.
- [x] 2.2 Add full integration coverage for `GitHub only`; verify no mirror endpoint receives a request during probing, manifest fallback, or download.
- [x] 2.3 Add full integration coverage for `Mirror preferred`; verify healthy mirrors are attempted before GitHub and GitHub remains the final eligible fallback.
- [x] 2.4 Document fixture usage and focused test filters in `docs/development/testing.md`; verify the documented commands run only the new deterministic integration suite.

## 3. Metadata and Transport Failure Matrix

- [x] 3.1 Cover GitHub rate limit and blocked GitHub API with signed-manifest fallback success and with all-manifest-source failure; verify selected source and manual download guidance are reported.
- [x] 3.2 Cover misleading, tampered, expired, wrong-repository, wrong-key and invalid-signature manifests; verify each has a stable failure category and no package download is attempted after metadata rejection.
- [x] 3.3 Cover slow mirrors, Range fallback, safe/unsafe redirects, 403, 404, 5xx, timeout, and connection reset; verify fallback order and maximum attempt limit are enforced.
- [x] 3.4 Update the update troubleshooting matrix with any newly asserted categories and confirm documented categories match test output.

## 4. Integrity and Replacement Safety Matrix

- [x] 4.1 Cover hash mismatch, truncated download, unsigned executable, invalid signature, wrong signer and valid signer fixtures; verify rejected packages delete staged artifacts and the product sentinel is unchanged.
- [x] 4.2 Cover all-source failure and ZIP safety failures through the full pipeline; verify `UpdateApplier` is never invoked and the canonical GitHub Releases URL remains available.
- [x] 4.3 Verify the matrix integration suite runs fully offline and the complete non-GUI test suite, architecture check and embedded-script check pass.

## Workflow follow-up

- Review and approve this test-only sub-change independently.
- Archive this change after its integration suite passes; do not archive the parent change yet.
