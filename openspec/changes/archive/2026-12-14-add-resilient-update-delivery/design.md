# Design

## Context

See `proposal.md` for motivation and the `update-delivery` spec for required behavior. The current updater obtains release metadata from `api.github.com`, downloads the GitHub asset URL, and supports only a single `PSF_UPDATE_MIRROR` prefix. SHA-256 verification is currently conditional on GitHub returning an asset digest, and there is no signed-manifest fallback or mirror health selection. The accepted product policy does not use Authenticode or code-signing certificates. The application already has a safe staging root, validated target replacement, rollback, and partial-success relaunch behavior that must remain unchanged.

## Goals / Non-Goals

**Goals:**

- Keep release identity and integrity anchored to GitHub or a signed manifest.
- Support optional user-configured mirror endpoints with deterministic fallback.
- Make mirror selection bounded, observable, and testable.
- Preserve compatibility with the current single-mirror environment variable.
- Keep manual GitHub download available when all automatic paths fail.
- Keep update authenticity in URL-independent metadata and SHA-256 without certificate installation or Windows publisher trust.

**Non-Goals:**

- Install or manage a third-party proxy service as part of the application.
- Operate, fund, upload to, or guarantee availability of project production mirrors.
- Trust arbitrary public GitHub proxies by default.
- Implement peer-to-peer, torrent, or LAN update distribution.
- Change release zip layout, updater directory replacement, or rollback semantics.
- Add a full download manager with background resume across application restarts.
- Add Authenticode, code-signing certificates, PFX handling, or user certificate installation.

## Decisions

### Separate release identity from asset transport

Release metadata resolution and package transport are separate concerns:

```text
Release identity + trusted asset record
  -> source candidate generation
  -> probe and source selection
  -> package download
  -> trusted SHA-256 verification
  -> existing staging and replacement flow
```

GitHub release metadata remains the default source of release identity. A signed `latest.json` manifest may provide the same identity when the GitHub API is unavailable. An asset mirror provides bytes only; it cannot change the version, asset name, size, or trusted hash.

Alternatives considered:

- Parse arbitrary mirrored GitHub API JSON: rejected because the mirror could alter both metadata and hash.
- Randomly choose mirrors: rejected because availability and trust are not implied by randomness.
- Use only GitHub API and mirror the asset: simpler, but still fails when API access is blocked or rate limited.

### Use a typed source model

Represent each candidate with a source record containing:

- stable id and display name;
- source kind (`GitHub` or `Mirror`);
- URL template supporting `{tag}`, `{asset}`, and `{url}` placeholders;
- priority and enabled state;
- optional probe URL/template when different from the download URL;
- ownership/trust classification.

The built-in default source list contains GitHub only. User-provided mirrors extend that list for their own environment. Public third-party proxies and user-hosted mirrors remain opt-in and are never silently promoted to project defaults.

Alternatives considered:

- Keep comma-separated strings only: insufficient for priorities, trust, probe behavior, and diagnostics.
- Put all URLs in code: rejected because endpoint changes should not require a rebuild.

### Resolve trusted metadata from GitHub or a signed manifest

The default flow queries GitHub Releases. If the API fails or is rate limited, the updater may fetch one or more `latest.json` manifests from user-configured mirrors. The manifest is accepted only when:

- it includes the expected repository id/name, version, channel, asset name, size, and SHA-256;
- it is signed by the product's update signing key embedded as a public key in the application;
- the signature and canonical payload validate;
- the requested application architecture and runtime package kind match.

Use ECDSA P-256 with SHA-256 for the manifest signature because .NET supports it directly and the public key can remain small. The private key exists only in the release workflow secret store.

Alternatives considered:

- Trust the mirror's HTTPS certificate only: protects transport, not malicious content from the mirror operator.
- Publish only a checksum next to the ZIP: a malicious mirror could alter both.
- Use GitHub's HTTPS response without signature: still trusted as canonical metadata, but not a fallback when GitHub is unavailable.

### Probe candidates with bounded lightweight requests

When user mirrors are enabled, `Auto` and `Mirror preferred` probing uses a range request for the first byte (`Range: bytes=0-0`) when supported, with a fallback `HEAD` request and a short timeout. Probes run concurrently with a configurable maximum. They do not download the complete package.

Selection uses:

1. successful response and expected content type/redirect behavior;
2. measured time to first response;
3. source policy/priority;
4. recent health state.

The best healthy source is cached for a short period. A failed probe is negatively cached for a shorter interval. No probe is treated as proof of package integrity.

Alternatives considered:

- Download a small arbitrary byte range: some mirrors rewrite or reject ranges; `bytes=0-0` is simpler and bounded.
- Race complete downloads: wastes bandwidth and creates multiple partial temp files.
- Probe once and never refresh: mirrors can change availability quickly.

### Keep download fallback bounded and security-aware

The downloader tries eligible sources in selected order. Transport failures, HTTP errors, and timeouts trigger fallback. A package that fails trusted SHA-256, trusted metadata, archive validation, or signed-manifest verification is rejected and its partial/staged file is deleted. The same failed source may not be retried in the same run unless a transient transport error is explicitly classified as retryable.

Default attempt limits:

- maximum three candidate probes in parallel;
- two seconds per probe by default;
- maximum three download attempts per update check;
- existing download timeout remains capped by an overall update deadline.

`GitHub only` disables every configured mirror. `Mirror preferred` tries user-enabled mirrors first and then GitHub as the final fallback. `Auto` orders by health, priority, and recent success.

### Require trusted hash and signed metadata only

The updater must not stage or install a package without a trusted SHA-256 from canonical GitHub metadata or a signed manifest. Before replacement, verify:

1. asset size is within the trusted record and configured limits;
2. SHA-256 matches;
3. any fallback manifest has a valid product ECDSA signature and the expected repository/version binding;
4. archive structure and resource limits are safe.

No mirror can override these checks. Current GitHub asset digests should be used when present. The release workflow must publish a SHA-256 asset manifest or signed release manifest so the check is always available. Authenticode and publisher fingerprints are not required, and the application does not request or install a code-signing certificate.

Alternative considered: require a certificate for Windows publisher identity. It was rejected because the product owner does not want to acquire, distribute, rotate, or install code-signing certificates. The accepted trade-off is that Windows may show an unknown-publisher or SmartScreen warning and enterprise application-control policies may block the executable.

### Preserve old configuration and provide an explicit migration path

The current `PSF_UPDATE_MIRROR` value continues to work as a single preferred mirror prefix. Add `PSF_UPDATE_MIRRORS` for a semicolon/comma-separated candidate list. Settings stores the source policy and custom list separately from release state.

Migration order:

1. read source policy and custom list; default to `Auto`;
2. fold `PSF_UPDATE_MIRROR` into the candidate list as an explicit user mirror with high priority;
3. keep GitHub as the only product default and include mirrors only when the user configured them;
4. show the effective source order in the update diagnostics.

### Expose source state without leaking secrets

Logs and UI progress include source id, display name, attempt number, latency, status, and selected source. URLs may be sanitized to remove query parameters and credentials. Never log tokens, private keys, signed download URLs with secrets, or full response bodies.

### Keep manual recovery canonical

All automatic failures keep the existing manual GitHub Releases path. The updater does not mark the application broken because mirrors are unavailable. A failed update check remains non-fatal at startup.

## Risks / Trade-offs

- **Mirror serves stale or modified bytes** -> Verify trusted metadata and SHA-256; reject, delete, and continue with another eligible source.
- **Mirror metadata is compromised** -> Only accept mirrored metadata with a valid product signature; GitHub remains canonical when available.
- **User mirror or public proxy has reliability or privacy risk** -> Do not enable by default; document opt-in behavior and make no uptime guarantee.
- **Latency probe does not predict throughput** -> Treat it as ordering only, retain download timeout and fallback.
- **DNS or HTTPS interception** -> Use system TLS validation plus signed metadata and SHA-256; do not disable TLS validation.
- **GitHub API rate limiting** -> Use signed manifest fallback and a bounded cache; manual download remains available.
- **User mirror operators change URL conventions** -> Use URL templates and allow user configuration updates without code changes.
- **Fallback increases total update time** -> Bound probes/attempts and negatively cache failed sources.
- **Release signing key rotation** -> Support a configured manifest-key set and publish new releases with an overlapping trusted key.
- **Unknown-publisher and SmartScreen warnings** -> Document the certificate-free policy and preserve manual GitHub download; do not claim Windows publisher trust.

## Migration Plan

1. Add source records, policy settings, and signed manifest models without changing the existing replacement pipeline.
2. Implement GitHub metadata parsing and signed-manifest verification behind feature tests.
3. Add candidate generation, bounded probes, source selection, and retry/fallback tests.
4. Require trusted SHA-256 and signed-manifest validation before staging; remove Authenticode and certificate requirements.
5. Add Settings and CLI policy controls while retaining current `PSF_UPDATE_MIRROR` behavior.
6. Publish the signed manifest and unified GitHub Release artifacts; no mirror deployment is required.
7. Verify GitHub-only defaults, user-configured Auto and mirror-preferred modes, all-fail, hash-mismatch, manifest-signature failure, certificate-free installation, and rate-limit scenarios.

Rollback is configuration-first: disable a bad mirror or return the policy to `GitHub only`. Application rollback uses the existing retained update backup. Release pipeline changes must retain the canonical GitHub asset and manual download page.

## Open Questions

None. The project will not operate production mirrors; users may configure compatible sources at their own discretion.
