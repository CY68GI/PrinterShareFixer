# Design

## Context

See `proposal.md` for motivation. The current working tree contains source policies, mirror/proxy probing, signed-manifest fallback, ECDSA public-key assets, signing utilities and release Secrets introduced by the in-progress update-delivery changes. Those changes have not been archived, but their remaining release gate is blocked on unavailable signing infrastructure. The product owner wants a smaller personal-project updater and explicitly excludes update signatures while retaining SMB-signing printer compatibility.

## Goals / Non-Goals

**Goals:**

- Restore one simple automatic update path: GitHub Releases only.
- Keep the existing safe staging, SHA-256, ZIP limits, directory swap, backup, rollback and restart behavior.
- Remove all update-signature, public-key, mirror, proxy, source-policy and fallback concepts from runtime, tests, release workflow and documentation.
- Preserve manual GitHub download when automatic update cannot run.
- Keep SMB-signing diagnostics and repair behavior untouched.

**Non-Goals:**

- Do not remove or rewrite SMB-signing registry, repair, policy or diagnostic features.
- Do not add another signing mechanism later in this change.
- Do not operate mirrors, proxies, CDNs or acceleration services.
- Do not promise authenticity against a compromised GitHub repository owner/account.
- Do not change the unified portable ZIP layout or printer-sharing repair flows.

## Decisions

### Use GitHub Releases as the only source

The updater reads GitHub release metadata and downloads the matching GitHub-hosted asset. It has no source policy, custom mirror list, environment-variable mirror overrides, probing, ordering or fallback. Users who cannot reach GitHub use a VPN or the manual release page outside the application.

This intentionally sacrifices acceleration options. Keeping untrusted mirrors without signed metadata would make mirror-provided bytes and hashes equally trusted, which is worse than offering only the canonical GitHub path.

### Trust GitHub metadata plus SHA-256, not local cryptography

The updater requires the asset digest returned by GitHub release metadata and independently computes the downloaded ZIP SHA-256. If either value is missing, malformed or different, the package is rejected and deleted. No local public key or private key participates in update trust.

The accepted trust boundary is GitHub repository/account security, TLS and the user's network trust. A compromised repository can publish a different release; the project explicitly accepts that personal-project risk instead of maintaining signing infrastructure.

### Delete update cryptography and acceleration code completely

Remove mirror/source models, probes, fallback coordinator, signed-manifest parser/verifier, public-key registry, detached signatures, signing tools, assets and release Secrets. Settings/CLI/API surface should expose only ordinary update check/download behavior and the manual release link. Existing legacy mirror settings are ignored or deleted during migration and never contacted.

Deleting the code is preferred over feature flags because dormant signing and proxy paths would keep obsolete dependencies, Secrets, UI and tests in the repository.

### Preserve the operational update pipeline

Keep the existing validated staging root, ZIP traversal/resource checks, target product-file validation, backup naming, rollback, legacy CLI cleanup and `RestartFailedExitCode` behavior. Only source selection, metadata signing and acceleration are removed.

### Keep release checksums as non-signing release metadata

`SHA256SUMS.txt` may remain for manual verification and release checks, but it is not a trust root. The application uses the GitHub asset digest; the checksum file does not authorize an update.

### Isolate SMB signing

Search and cleanup tasks must explicitly exclude `RequireSecuritySignature`, SMB-signing UI options, diagnostics and printer compatibility steps. The term “signature” in update code and SMB configuration must not be conflated.

## Risks / Trade-offs

- **GitHub account or repository compromise enables malicious updates** -> Use strong account security and repository protections; document that no cryptographic release signature protects against this case.
- **GitHub is unavailable in some networks** -> Preserve manual release access; users may use network/VPN tooling outside the application.
- **Unsigned EXE triggers SmartScreen or enterprise blocks** -> Document the limitation and do not claim Windows publisher trust.
- **Legacy mirror settings remain on disk** -> Ignore and delete only the obsolete update-source setting while preserving unrelated user data.
- **Cleanup accidentally removes SMB signing features** -> Add explicit regression tests and repository scans scoped to update modules/files.
- **Two older update changes remain active with superseded requirements** -> Reconcile their task/spec status during implementation and archive or abandon only the obsolete portions after the simplified capability is validated.

## Migration Plan

1. Remove mirror/proxy source configuration, probing, fallback, UI, CLI options and related environment variables.
2. Remove signed-manifest, public-key, signature-asset, signing-tool and release-Secret code and workflow steps.
3. Simplify update checking, errors and diagnostics to GitHub-only SHA-256 behavior.
4. Update tests, README, troubleshooting, release documentation and version/changelog.
5. Verify printer-repair and SMB-signing tests are unchanged.
6. Reconcile the superseded `add-resilient-update-delivery` and `validate-final-update-release` plans before archiving this cleanup.

Rollback of the application update remains the existing `.old-*` directory backup. This change introduces no new remote service or secret.

## Open Questions

None.
