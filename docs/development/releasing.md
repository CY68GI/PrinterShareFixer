# Releasing PrinterShareFixer

## Trust Boundary

Automatic updates use only `CY68GI/PrinterShareFixer` GitHub Releases. The application requires the SHA-256 digest reported by GitHub's release metadata and compares it with the downloaded ZIP. GitHub repository controls, account security, HTTPS and the network are therefore the update trust boundary.

There is no update-manifest signature, public signing key, certificate or release Secret. A compromised GitHub repository can publish different code; do not describe the release as publisher-signed. The executable is also unsigned, so Windows SmartScreen may show an unknown-publisher warning.

`SHA256SUMS.txt` is generated for manual integrity verification and release checks. It is not a signature and is not used as the updater's trust root.

## Version and Tag

Set `<Version>` in `src/PrinterShareFixer/PrinterShareFixer.csproj`, update the embedded release notes, `CHANGELOG.md` and `README.md`, then create the matching tag:

```powershell
git tag -a v1.7.0 -m "v1.7.0"
git push origin v1.7.0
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

The tag-only publish job receives `contents: write` permission, downloads that artifact, repeats the release-candidate checks, creates or updates the GitHub Release, removes stale release assets and uploads the two current assets. It then queries the public GitHub API and downloads both public asset URLs to verify sizes, SHA-256 values and the ZIP's GitHub-provided digest.

No configured GitHub Secret is required. The workflow uses the built-in `github.token` only for its own repository release.

## Preflight

Run the checksum and release-artifact self-tests before tagging:

```powershell
pwsh -NoProfile -File tools/check-release-workflow.ps1
pwsh -NoProfile -File tools/test-release-checksums.ps1
pwsh -NoProfile -File tools/test-release-artifacts.ps1
```

After building locally, create and verify the candidate metadata with:

```powershell
pwsh -NoProfile -File package.ps1 -Variant FrameworkDependent
pwsh -NoProfile -File tools/create-release-checksums.ps1
pwsh -NoProfile -File tools/check-release-artifacts.ps1 -Version 1.7.0
```

After publication, verify the public release with an authenticated GitHub CLI:

```powershell
pwsh -NoProfile -File tools/verify-github-release.ps1 -Tag v1.7.0 -Version 1.7.0
```

## Failure and Recovery

The workflow stops before publishing if the tag/version binding, package layout, checksum set or local archive checks fail. If publication succeeds but the final public check detects a missing digest, unexpected asset or byte mismatch, treat the Release as incomplete and fix the workflow or release metadata before announcing the version.

Rerunning a tag workflow is safe: expected assets are replaced, and assets not present in the new verified candidate are removed. Local backup of the installed product remains the updater's rollback path; the release workflow does not deploy mirrors or any remote service.
