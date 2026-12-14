# Releasing PrinterShareFixer

## Trust Boundary

Automatic updates use `CY68GI/PrinterShareFixer` GitHub Releases as the sole authority for version, asset name, release notes and SHA-256. The application may download the same ZIP from `CY68EWZRY/PrinterShareFixer` Gitee Releases when measured connectivity is better. GitHub repository controls, account security, HTTPS and the network are therefore the update trust boundary; Gitee is transport only.

There is no update-manifest signature, public signing key or certificate. A compromised GitHub repository can publish different code; do not describe the release as publisher-signed. A Gitee API token is a release credential only and cannot alter the runtime trust root. The executable is also unsigned, so Windows SmartScreen may show an unknown-publisher warning.

`SHA256SUMS.txt` is generated for manual integrity verification and release checks. It is not a signature and is not used as the updater's trust root.

## Version and Tag

Set `<Version>` in `src/PrinterShareFixer/PrinterShareFixer.csproj`, update the embedded release notes, `CHANGELOG.md` and `README.md`, then create and push the matching tag to both remotes:

```powershell
git tag -a v1.8.0 -m "v1.8.0"
git push origin v1.8.0
git push gitee v1.8.0
```

The publish job fails unless the pushed tag exactly matches `v<Version>`. The release pipeline produces only the unified framework-dependent ZIP:

```text
PrinterShareFixer-<version>-win-x64-requires-dotnet.zip
SHA256SUMS.txt
```

## Tag Workflow

The read-only build job:

1. checks embedded PowerShell scripts and project architecture;
2. restores, builds and runs the non-GUI test suite;
3. packages and validates the framework-dependent product;
4. creates and verifies `SHA256SUMS.txt`, archive paths and required product files;
5. uploads the ZIP and checksum file as a workflow artifact.

The tag-only publish job receives `contents: write` permission, downloads that artifact, repeats the release-candidate checks, creates or updates the GitHub Release, and uploads the two current assets. It then creates or updates the Gitee Release through the Gitee API, uploads the same two assets, and verifies the public Gitee attachment URLs against the local sizes and SHA-256. Gitee API metadata does not provide the update trust hash; the verifier only proves the mirror publication matches the already validated GitHub candidate.

The workflow uses the built-in `github.token` for GitHub and requires a repository Secret named `GITEE_ACCESS_TOKEN` for Gitee. The token needs permission to create/update the Gitee Release and upload attachments. Never print it, put it in a URL shown in logs, commit it, or treat it as an update-signing key.

## Preflight

Run the checksum and release-artifact self-tests before tagging:

```powershell
pwsh -NoProfile -File tools/check-release-workflow.ps1
pwsh -NoProfile -File tools/test-release-checksums.ps1
pwsh -NoProfile -File tools/test-release-artifacts.ps1
pwsh -NoProfile -File tools/test-gitee-release-artifacts.ps1
```

After building locally, create and verify the candidate metadata with:

```powershell
pwsh -NoProfile -File package.ps1 -Variant FrameworkDependent
pwsh -NoProfile -File tools/create-release-checksums.ps1
pwsh -NoProfile -File tools/check-release-artifacts.ps1 -Version 1.8.0
```

After publication, verify the public release with an authenticated GitHub CLI:

```powershell
pwsh -NoProfile -File tools/verify-github-release.ps1 -Tag v1.8.0 -Version 1.8.0
pwsh -NoProfile -File tools/verify-gitee-release.ps1 -Tag v1.8.0 -Version 1.8.0
```

## Failure and Recovery

The workflow stops before publishing if the tag/version binding, package layout, checksum set or local archive checks fail. If GitHub publication succeeds but Gitee publication or the final public check fails, treat the two-platform Release as incomplete and rerun the tag workflow after fixing the credential or service. If either platform reports a missing, oversized or hash-mismatched asset, do not announce the version.

Rerunning a tag workflow is safe: expected GitHub/Gitee assets are replaced, and stale expected Gitee attachments are removed before upload. Local backup of the installed product remains the updater's rollback path. The updater uses no IP geolocation and no user-configured mirrors; Gitee is the sole optional transport route.
