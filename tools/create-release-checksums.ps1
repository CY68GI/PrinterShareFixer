<#
    Creates SHA256SUMS.txt for the unified framework-dependent release ZIP.
    The checksum file is release metadata for manual verification; it is not a
    signature and is not used as the updater's trust root.
#>
[CmdletBinding()]
param(
    [string]$ReleaseDirectory = (Join-Path $PSScriptRoot '..\release'),
    [string]$Version = '',
    [string[]]$ExpectedFiles = @()
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$releaseRoot = [System.IO.Path]::GetFullPath($ReleaseDirectory)
if (-not (Test-Path -LiteralPath $releaseRoot -PathType Container)) {
    throw "Release directory not found: $releaseRoot"
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    $projectPath = Join-Path $PSScriptRoot '..\src\PrinterShareFixer\PrinterShareFixer.csproj'
    $versionMatch = [regex]::Match(
        (Get-Content -LiteralPath $projectPath -Raw -Encoding UTF8),
        '<Version>([^<]+)</Version>')
    if (-not $versionMatch.Success) {
        throw 'Could not read the product version from PrinterShareFixer.csproj.'
    }
    $Version = $versionMatch.Groups[1].Value.Trim()
}
if ($Version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$') {
    throw "Invalid release version: $Version"
}

if ($ExpectedFiles.Count -eq 0) {
    $ExpectedFiles = @("PrinterShareFixer-$Version-win-x64-requires-dotnet.zip")
}

$seen = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
$files = [System.Collections.Generic.List[System.IO.FileInfo]]::new()
foreach ($name in $ExpectedFiles) {
    if ([string]::IsNullOrWhiteSpace($name) -or [System.IO.Path]::GetFileName($name) -ne $name) {
        throw "Invalid release filename: $name"
    }
    if (-not $seen.Add($name)) {
        throw "Duplicate release filename: $name"
    }

    $path = Join-Path $releaseRoot $name
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Release asset not found: $path"
    }
    $files.Add((Get-Item -LiteralPath $path))
}

$lines = foreach ($file in $files | Sort-Object Name) {
    $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $($file.Name)"
}

$checksumPath = Join-Path $releaseRoot 'SHA256SUMS.txt'
[System.IO.File]::WriteAllText(
    $checksumPath,
    (($lines -join "`n") + "`n"),
    [System.Text.UTF8Encoding]::new($false))

& (Join-Path $PSScriptRoot 'check-release-checksums.ps1') `
    -ReleaseDirectory $releaseRoot `
    -ExpectedFiles $ExpectedFiles

Write-Host "Created SHA256SUMS.txt for $($ExpectedFiles.Count) release asset(s)." -ForegroundColor Green
