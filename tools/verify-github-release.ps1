<#
    Verifies a published GitHub Release through public metadata and asset URLs.
    The ZIP's GitHub API digest must exist and equal the locally verified hash.
    This check does not use or require an update-signing key.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^v[0-9]+\.[0-9]+\.[0-9]+$')]
    [string]$Tag,
    [Parameter(Mandatory)]
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+$')]
    [string]$Version,
    [string]$ReleaseDirectory = (Join-Path $PSScriptRoot '..\release'),
    [string]$Repository = 'CY68GI/PrinterShareFixer'
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

if ($Tag -ne "v$Version") {
    throw "Release tag '$Tag' does not match product version v$Version."
}
if ($Repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$') {
    throw "Invalid GitHub repository name: $Repository"
}

$releaseRoot = [System.IO.Path]::GetFullPath($ReleaseDirectory)
& (Join-Path $PSScriptRoot 'check-release-artifacts.ps1') `
    -ReleaseDirectory $releaseRoot `
    -Version $Version

$packageName = "PrinterShareFixer-$Version-win-x64-requires-dotnet.zip"
$expectedNames = @($packageName, 'SHA256SUMS.txt')
$localAssets = @{}
foreach ($name in $expectedNames) {
    $path = Join-Path $releaseRoot $name
    $file = Get-Item -LiteralPath $path
    $localAssets[$name] = @{
        Size = $file.Length
        Sha256 = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    }
}

$endpoint = "repos/$Repository/releases/tags/$Tag"
$releaseJson = & gh api $endpoint
if ($LASTEXITCODE -ne 0) {
    throw "Could not read GitHub Release $Tag."
}

try {
    $release = (($releaseJson -join "`n") | ConvertFrom-Json)
} catch {
    throw "GitHub Release metadata for $Tag was not valid JSON."
}
if ($release.tag_name -cne $Tag) {
    throw "GitHub Release tag mismatch: expected '$Tag', received '$($release.tag_name)'."
}
if ($release.draft -eq $true -or $release.prerelease -eq $true) {
    throw "GitHub Release $Tag must be published and marked as a full release."
}

$remoteAssets = @{}
foreach ($asset in @($release.assets)) {
    $name = [string]$asset.name
    if ($remoteAssets.ContainsKey($name)) {
        throw "GitHub Release contains duplicate asset name: $name"
    }
    $remoteAssets[$name] = $asset
}

$missing = @($expectedNames | Where-Object { -not $remoteAssets.ContainsKey($_) })
$unexpected = @($remoteAssets.Keys | Where-Object { $_ -notin $expectedNames })
if ($missing.Count -gt 0) {
    throw "GitHub Release is missing assets: $($missing -join ', ')"
}
if ($unexpected.Count -gt 0) {
    throw "GitHub Release contains unexpected assets: $($unexpected -join ', ')"
}

$canonicalPrefix = "https://github.com/$Repository/releases/download/$Tag/"
foreach ($name in $expectedNames) {
    $asset = $remoteAssets[$name]
    $local = $localAssets[$name]
    if ([int64]$asset.size -ne [int64]$local.Size) {
        throw "GitHub Release asset size mismatch: $name"
    }
    if (-not ([string]$asset.browser_download_url).StartsWith($canonicalPrefix, [System.StringComparison]::Ordinal)) {
        throw "GitHub Release asset URL is not canonical: $name"
    }

    if ($name -eq $packageName) {
        $expectedDigest = "sha256:$($local.Sha256)"
        if (([string]$asset.digest).ToLowerInvariant() -cne $expectedDigest) {
            throw "GitHub Release ZIP digest is missing or does not match $($local.Sha256)."
        }
    }
}

$tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
$temp = [System.IO.Path]::GetFullPath((Join-Path $tempRoot "psf-release-verify-$([guid]::NewGuid().ToString('N'))"))
if (-not $temp.StartsWith($tempRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw 'Release verification path escaped the operating system temp directory.'
}
New-Item -ItemType Directory -Path $temp | Out-Null

try {
    foreach ($name in $expectedNames) {
        $asset = $remoteAssets[$name]
        $target = Join-Path $temp $name
        $downloaded = $false
        for ($attempt = 1; $attempt -le 3 -and -not $downloaded; $attempt++) {
            try {
                Invoke-WebRequest `
                    -Uri $asset.browser_download_url `
                    -OutFile $target `
                    -Headers @{ 'User-Agent' = "PrinterShareFixer-release-verifier/$Version" } `
                    -MaximumRedirection 5 `
                    -UseBasicParsing
                $downloaded = $true
            } catch {
                if ($attempt -eq 3) { throw }
                Start-Sleep -Seconds $attempt
            }
        }

        $local = $localAssets[$name]
        $downloadedHash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()
        if ((Get-Item -LiteralPath $target).Length -ne $local.Size -or $downloadedHash -cne $local.Sha256) {
            throw "Downloaded GitHub Release asset does not match the verified candidate: $name"
        }
    }
} finally {
    if (Test-Path -LiteralPath $temp) {
        Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction Stop
    }
}

Write-Host "Verified published GitHub Release $Tag." -ForegroundColor Green
Write-Host "  ZIP digest: sha256:$($localAssets[$packageName].Sha256)"
Write-Host "  public assets: $($expectedNames -join ', ')"
