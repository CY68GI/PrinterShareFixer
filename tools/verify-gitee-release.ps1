<#
    Verifies the public Gitee Release attachment set against the already
    validated local ZIP and SHA256SUMS.txt. Gitee metadata is never treated as
    an update trust root; this check only proves the mirrored publication.
#>
[CmdletBinding()]
param(
    [string]$Tag = '',
    [string]$Version = '',
    [string]$ReleaseDirectory = (Join-Path $PSScriptRoot '..\release'),
    [string]$Repository = 'CY68EWZRY/PrinterShareFixer',
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

function Get-ExpectedNames {
    param([string]$ExpectedVersion)
    return @(
        "PrinterShareFixer-$ExpectedVersion-win-x64-requires-dotnet.zip"
        'SHA256SUMS.txt'
    )
}

function Get-AssetMap {
    param($Assets, [string[]]$ExpectedNames)
    $map = @{}
    foreach ($asset in @($Assets)) {
        if ($null -eq $asset) { continue }
        $name = [string]$asset.name
        if ($name -notin $ExpectedNames) { continue }
        if ($map.ContainsKey($name)) {
            throw "Gitee Release contains duplicate expected asset: $name"
        }
        $map[$name] = $asset
    }
    return $map
}

function Assert-TrustedGiteeUrl {
    param([string]$Value)
    $uri = $null
    if (-not [Uri]::TryCreate($Value, [UriKind]::Absolute, [ref]$uri)) {
        throw "Gitee asset URL is invalid: $Value"
    }
    $trusted = $uri.Scheme -eq [Uri]::UriSchemeHttps -and (
        $uri.Host -eq 'gitee.com' -or $uri.Host.EndsWith('.gitee.com', [StringComparison]::OrdinalIgnoreCase))
    if (-not $trusted) {
        throw "Gitee asset URL is not on a trusted Gitee host: $Value"
    }
}

function Assert-AssetRecord {
    param(
        [string]$Name,
        [string]$LocalPath,
        $RemoteAsset
    )

    if ($null -eq $RemoteAsset) {
        throw "Gitee Release is missing required asset: $Name"
    }
    if ([string]$RemoteAsset.name -ne $Name) {
        throw "Gitee Release asset name mismatch: expected $Name"
    }
    $url = [string]$RemoteAsset.browser_download_url
    Assert-TrustedGiteeUrl -Value $url
    $local = Get-Item -LiteralPath $LocalPath
    if ($null -ne $RemoteAsset.size -and [int64]$RemoteAsset.size -gt 0 -and [int64]$RemoteAsset.size -ne $local.Length) {
        throw "Gitee Release size mismatch: $Name"
    }
    return $url
}

function Assert-DownloadedFile {
    param([string]$DownloadedPath, [string]$ExpectedPath)
    $actual = (Get-FileHash -LiteralPath $DownloadedPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $expected = (Get-FileHash -LiteralPath $ExpectedPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -cne $expected) {
        throw "Gitee Release asset SHA-256 mismatch: $([IO.Path]::GetFileName($ExpectedPath))"
    }
}

function Assert-Throws {
    param([scriptblock]$Action, [string]$Case)
    $thrown = $false
    try { & $Action } catch { $thrown = $true }
    if (-not $thrown) { throw "Gitee verifier self-test expected rejection: $Case" }
}

if ($SelfTest) {
    $temp = Join-Path ([IO.Path]::GetTempPath()) ("psf-gitee-verify-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $temp | Out-Null
    try {
        $goodPath = Join-Path $temp 'good.zip'
        $badPath = Join-Path $temp 'bad.zip'
        [IO.File]::WriteAllBytes($goodPath, [byte[]](1, 2, 3, 4))
        [IO.File]::WriteAllBytes($badPath, [byte[]](4, 3, 2, 1))
        $local = Get-Item -LiteralPath $goodPath
        $asset = [pscustomobject]@{
            name = 'good.zip'
            size = $local.Length
            browser_download_url = 'https://gitee.com/CY68EWZRY/PrinterShareFixer/attach_files/1/download/good.zip'
        }
        Assert-AssetRecord -Name 'good.zip' -LocalPath $goodPath -RemoteAsset $asset | Out-Null
        Assert-DownloadedFile -DownloadedPath $goodPath -ExpectedPath $goodPath
        Assert-Throws -Case 'missing asset' -Action { Assert-AssetRecord -Name 'good.zip' -LocalPath $goodPath -RemoteAsset $null | Out-Null }
        Assert-Throws -Case 'stale asset name' -Action {
            Assert-AssetRecord -Name 'good.zip' -LocalPath $goodPath -RemoteAsset ([pscustomobject]@{
                name = 'stale.zip'; size = $local.Length; browser_download_url = $asset.browser_download_url
            }) | Out-Null
        }
        Assert-Throws -Case 'oversized asset' -Action {
            Assert-AssetRecord -Name 'good.zip' -LocalPath $goodPath -RemoteAsset ([pscustomobject]@{
                name = 'good.zip'; size = $local.Length + 1; browser_download_url = $asset.browser_download_url
            }) | Out-Null
        }
        Assert-Throws -Case 'untrusted URL' -Action {
            Assert-AssetRecord -Name 'good.zip' -LocalPath $goodPath -RemoteAsset ([pscustomobject]@{
                name = 'good.zip'; size = $local.Length; browser_download_url = 'https://example.invalid/good.zip'
            }) | Out-Null
        }
        Assert-Throws -Case 'duplicate expected asset' -Action {
            Get-AssetMap -Assets @($asset, $asset) -ExpectedNames @('good.zip') | Out-Null
        }
        Assert-Throws -Case 'hash mismatch' -Action {
            Assert-DownloadedFile -DownloadedPath $badPath -ExpectedPath $goodPath
        }
        Write-Host 'Gitee verifier self-test passed: missing, duplicate, oversized, untrusted URL and hash mismatch rejected.'
        exit 0
    }
    finally {
        if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
    }
}

if ($Tag -ne "v$Version") {
    throw "Gitee tag '$Tag' does not match product version 'v$Version'."
}
if ($Tag -notmatch '^v[0-9]+\.[0-9]+\.[0-9]+$' -or $Version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$') {
    throw 'Gitee tag or product version is not a valid release identity.'
}
if ($Repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$') {
    throw "Invalid Gitee repository name: $Repository"
}

$releaseRoot = [System.IO.Path]::GetFullPath($ReleaseDirectory)
$names = Get-ExpectedNames -ExpectedVersion $Version
& (Join-Path $PSScriptRoot 'check-release-artifacts.ps1') `
    -ReleaseDirectory $releaseRoot `
    -Version $Version

$releaseUri = "https://gitee.com/api/v5/repos/$Repository/releases/tags/$([Uri]::EscapeDataString($Tag))"
try {
    $response = Invoke-WebRequest `
        -Method Get `
        -Uri $releaseUri `
        -Headers @{ 'User-Agent' = "PrinterShareFixer-gitee-verifier/$Version" } `
        -UseBasicParsing `
        -MaximumRedirection 5 `
        -SkipHttpErrorCheck `
        -ErrorAction Stop
}
catch {
    throw 'Could not query Gitee Release metadata.'
}
if ($response.StatusCode -eq 404) {
    throw "Gitee Release $Tag does not exist."
}
if ($response.StatusCode -lt 200 -or $response.StatusCode -ge 300) {
    throw "Gitee Release metadata returned HTTP $($response.StatusCode)."
}
try {
    $release = $response.Content | ConvertFrom-Json
} catch {
    throw 'Gitee Release metadata was not valid JSON.'
}
if ([string]$release.tag_name -ne $Tag) {
    throw "Gitee Release tag mismatch: expected '$Tag', received '$($release.tag_name)'."
}

$map = Get-AssetMap -Assets $release.assets -ExpectedNames $names
$temp = Join-Path ([IO.Path]::GetTempPath()) ("psf-gitee-download-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    foreach ($name in $names) {
        $remote = $map[$name]
        $url = Assert-AssetRecord -Name $name -LocalPath (Join-Path $releaseRoot $name) -RemoteAsset $remote
        $target = Join-Path $temp $name
        Invoke-WebRequest `
            -Method Get `
            -Uri $url `
            -OutFile $target `
            -Headers @{ 'User-Agent' = "PrinterShareFixer-gitee-verifier/$Version" } `
            -UseBasicParsing `
            -MaximumRedirection 5
        Assert-DownloadedFile -DownloadedPath $target -ExpectedPath (Join-Path $releaseRoot $name)
    }
}
finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
}

Write-Host "Verified published Gitee Release $Tag."
Write-Host "  public assets: $($names -join ', ')"
