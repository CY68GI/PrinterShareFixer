# Design

## Context

See `proposal.md` for motivation and `specs/update-delivery/spec.md` plus `specs/portable-release/spec.md` for the behavioral contract. The current updater obtains GitHub release metadata in `UpdateChecker`, uses the GitHub-specific converter, and allows asset downloads from GitHub and GitHub asset redirect hosts only. The current release workflow publishes one framework-dependent ZIP and `SHA256SUMS.txt` to GitHub.

The Gitee repository is public and exposes the documented endpoints:

- `GET /v5/repos/{owner}/{repo}/releases/tags/{tag}`
- `POST /v5/repos/{owner}/{repo}/releases`
- `POST /v5/repos/{owner}/{repo}/releases/{release_id}/attach_files`
- `GET /v5/repos/{owner}/{repo}/releases/latest`

The Gitee release attachment schema includes `name`, `size` and `browser_download_url`, but does not provide a SHA-256 digest equivalent to GitHub's asset digest. Therefore Gitee must not become the metadata or hash authority.

## Goals / Non-Goals

**Goals:**

- Improve download speed by selecting a transport endpoint based on observed reachability and latency.
- Preserve GitHub as the authoritative version, filename, release notes and SHA-256 source.
- Permit one bounded, auditable fallback between the matching GitHub and Gitee endpoints.
- Publish byte-identical assets to both release platforms.
- Keep the change compatible with the existing no-update-signature policy.
- Preserve storage limits, archive safety, staging validation, backup, rollback and restart behavior.

**Non-Goals:**

- Gitee-only automatic discovery when GitHub metadata is unavailable.
- IP geolocation, Windows region, locale or time-zone detection as the routing mechanism.
- User-defined mirrors or public proxy configuration.
- Reintroducing update signatures, signing keys or certificate requirements.
- Supporting different versions or different ZIP bytes on the two release platforms.
- Downloading more than the small probe response before the final selected transport is chosen.

## Decisions

### Keep GitHub metadata as the only release identity and trust root

The existing GitHub metadata converter remains the first step. It supplies the release version, asset name, release notes, canonical page and expected SHA-256. Gitee lookup occurs only after a GitHub update candidate has been accepted.

The Gitee locator will request the exact GitHub tag from the Gitee API and require the exact selected asset filename. A Gitee response may provide a candidate URL, but its version, digest and other fields will never replace GitHub data.

Alternatives rejected:

- Query Gitee first and use its metadata as an independent authority: it would split the trust boundary and could publish a different version without GitHub noticing.
- Use Gitee `SHA256SUMS.txt` as the trust root: the current project has explicitly removed update signatures and trusts GitHub metadata; changing that policy is out of scope.
- Trust an arbitrary Gitee attachment with no GitHub hash: unacceptable because the download could be replaced.

### Route by measured endpoint behavior, not geolocation

After a matching Gitee URL is found, the updater will probe the GitHub and Gitee download endpoints with a short bounded request, such as a byte-range request or a headers-only request where supported. Probes run with cancellation and a small timeout and do not consume the complete asset.

The successful endpoint with the lower measured latency wins. A tie can prefer Gitee because it is the intended domestic acceleration path, but the choice is deterministic and based on observed behavior. If one probe fails, the other successful endpoint is selected. The probe result is a transport hint, not a trust decision.

Alternatives rejected:

- Public-IP geolocation: adds a third-party service, privacy exposure and VPN/proxy misclassification.
- Windows region or locale: describes device settings, not current network reachability.
- Always trying Gitee first: adds a timeout to foreign users and is less adaptive than a short probe.
- Parallel full downloads: doubles bandwidth and complicates integrity/error handling.

### Keep discovery and transport separate

The release object will expose a GitHub canonical asset URL and, when available, a Gitee transport candidate. A transport-selection layer returns an ordered list containing at most the chosen endpoint first and the other matching endpoint second. The existing downloader will receive one endpoint at a time and retain the expected hash from GitHub.

This keeps the update loop small:

```text
GitHub metadata
     |
     v
GitHub asset name + SHA-256 + GitHub URL
     |
     +--> exact Gitee tag/asset lookup --> Gitee URL (optional)
     |
     +--> bounded endpoint probe (max 2 seconds)
                |
          +-----+-----+
          v           v
       Gitee       GitHub
       first       first
          \           /
           \         /
            SHA-256 check against GitHub
                    |
             mismatch/transport
              failure -> one other endpoint
                    |
                 both fail -> manual links
```

The normal maximum is two download attempts. No arbitrary source is added to the candidate list.

### Validate provider-specific hosts and redirects

Current URL validation accepts only canonical GitHub asset URLs and trusted GitHub asset redirects. The new design will keep a provider-specific allowlist:

- GitHub: canonical GitHub asset URL, with redirects limited to GitHub or trusted GitHub asset hosts.
- Gitee: the public attachment URL returned by the Gitee Release API, with redirects limited to Gitee-controlled download hosts.

The exact Gitee redirect host set must be verified against a real published attachment before implementation is considered complete. The API may return an attachment endpoint that redirects to a CDN; that destination will be explicitly allowlisted rather than accepting any HTTPS URL.

Alternatives rejected:

- Allowing any HTTPS URL: turns the updater into an open redirect/downloader.
- Following automatic redirects without inspecting each hop: makes host validation unreliable.
- Treating Gitee's API URL as trusted bytes without GitHub hash verification: bypasses the chosen trust model.

### Preserve the current safe download and staging pipeline

The existing SHA-256 verifier, maximum download/extracted size checks, file-count limit, ZIP traversal and duplicate-path checks, required product-file validation, staging-root restriction, directory replacement, `.old-*` backup, rollback and restart-failure exit code remain mandatory. Gitee support changes only URL discovery, endpoint selection and bounded retry behavior.

The download attempt diagnostics will gain a provider label (`GitHub` or `Gitee`), selected/failed endpoint, probe latency, final selected transport and integrity result. Existing secrets, query strings and fragments remain sanitized in logs.

### Publish the same bytes to both platforms

The release workflow will retain its read-only build and validated candidate stages. On a matching `v*` tag, it will publish the same ZIP and `SHA256SUMS.txt` to GitHub and Gitee. Gitee API publication will use a repository release credential, not an update signing key. The workflow will fail if the Gitee Release is missing the expected filename or if the public Gitee attachment does not match the locally validated size and SHA-256.

The initial publication sequence can be GitHub first and Gitee second because GitHub is the authoritative metadata platform. If Gitee publication fails, rerunning the tag workflow must be idempotent: update the existing Gitee Release, remove stale attachments and upload the current validated pair.

Alternatives rejected:

- Gitee-only manual upload: simple, but easy to publish an incomplete or mismatched release.
- Publish Gitee from a Gitee-hosted automation instead of GitHub Actions: adds another CI system and a second build recipe.
- Require different Gitee-specific artifacts: violates the one-ZIP portable release contract.

## Risks / Trade-offs

- **Gitee attachment URLs or redirects change** → Treat URL resolution as a tested adapter; fail closed to GitHub and document the allowlist update procedure.
- **Gitee publication credential leaks** → Store it only as a GitHub Actions secret with repository release scope; never place it in source, logs or release assets.
- **Latency probes produce false positives** → Use short timeouts, require a valid HTTP response and still validate the complete downloaded ZIP against the GitHub hash.
- **Probe adds latency** → Run the two probes concurrently and cap the total probe window; do not run any probe when no update exists.
- **Gitee has a smaller attachment limit or temporary API outage** → Probe/publish only public attachments, surface manual links and make tag publication retryable.
- **The two release platforms drift** → Verify tag, filename, size, SHA-256 and `SHA256SUMS.txt` after publication; fail the release workflow on mismatch.
- **Users see provider-specific failures** → Keep concise provider labels and a manual link for both platforms in GUI and CLI output.

## Migration Plan

1. Add Gitee Release API parsing, exact tag/asset matching and public URL validation.
2. Add concurrent bounded probes and a single safe fallback using the unchanged GitHub hash verifier.
3. Add provider-aware diagnostics and manual links to the GUI and CLI.
4. Extend the tag workflow to create/update the Gitee Release and upload the same ZIP and checksum file.
5. Publish a test tag to both platforms, verify anonymous Gitee download, redirect hosts, byte size and SHA-256, then enable the workflow for normal releases.
6. If Gitee is unavailable or an asset differs, GitHub remains a usable manual and automatic path; no client migration is required.

Rollback is configuration-first: disable the Gitee transport selection and continue using the existing GitHub downloader. The installed application's existing `.old-*` backup remains the rollback mechanism for application replacement, not for release publication.

## Open Questions

None that block this plan. The exact Gitee CDN redirect host allowlist and attachment size limit will be verified with the first real Gitee Release during implementation and recorded in the release verification evidence.
