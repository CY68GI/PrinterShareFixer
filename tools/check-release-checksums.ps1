<#
    Verifies SHA256SUMS.txt contains exactly one valid entry for every expected
    release file and no unknown entries.
#>
param(
    [Parameter(Mandatory)]
    [string]$ReleaseDirectory,
    [Parameter(Mandatory)]
    [string[]]$ExpectedFiles
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$releaseRoot = [System.IO.Path]::GetFullPath($ReleaseDirectory)
$checksumPath = Join-Path $releaseRoot 'SHA256SUMS.txt'
if (-not (Test-Path -LiteralPath $checksumPath -PathType Leaf)) {
    throw "Checksum file not found: $checksumPath"
}

$expected = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
foreach ($name in $ExpectedFiles) {
    if ([string]::IsNullOrWhiteSpace($name) -or [System.IO.Path]::GetFileName($name) -ne $name) {
        throw "Invalid expected checksum filename: $name"
    }
    if (-not $expected.Add($name)) {
        throw "Duplicate expected checksum filename: $name"
    }

    $filePath = Join-Path $releaseRoot $name
    if (-not (Test-Path -LiteralPath $filePath -PathType Leaf)) {
        throw "Expected release file not found: $name"
    }
}

$entries = @{}
foreach ($line in Get-Content -LiteralPath $checksumPath -Encoding UTF8) {
    if ([string]::IsNullOrWhiteSpace($line)) {
        continue
    }
    if ($line -notmatch '^([A-Fa-f0-9]{64})\s{2}([^/\\]+)$') {
        throw "Malformed checksum entry: $line"
    }

    $hash = $Matches[1].ToLowerInvariant()
    $name = $Matches[2]
    if ($entries.ContainsKey($name)) {
        throw "Duplicate checksum entry: $name"
    }
    if (-not $expected.Contains($name)) {
        throw "Unknown checksum entry: $name"
    }

    $entries[$name] = $hash
}

foreach ($name in $expected) {
    if (-not $entries.ContainsKey($name)) {
        throw "Missing checksum entry: $name"
    }

    $actual = (Get-FileHash -LiteralPath (Join-Path $releaseRoot $name) -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -ne $entries[$name]) {
        throw "SHA256SUMS mismatch: $name"
    }
}

Write-Host "Verified exact SHA256SUMS set for $($expected.Count) file(s)." -ForegroundColor Green
