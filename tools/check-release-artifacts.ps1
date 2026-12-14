<#
    Verifies a release candidate contains exactly one unified framework-dependent
    ZIP and a matching SHA256SUMS.txt. It also checks the archive root consumed by
    the updater. SHA-256 is integrity metadata; GitHub's release asset digest is
    the updater's trust input.
#>
[CmdletBinding()]
param(
    [string]$ReleaseDirectory = (Join-Path $PSScriptRoot '..\release'),
    [Parameter(Mandatory)]
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$releaseRoot = [System.IO.Path]::GetFullPath($ReleaseDirectory)
if (-not (Test-Path -LiteralPath $releaseRoot -PathType Container)) {
    throw "Release directory not found: $releaseRoot"
}

$packageName = "PrinterShareFixer-$Version-win-x64-requires-dotnet.zip"
$packagePath = Join-Path $releaseRoot $packageName
$checksumPath = Join-Path $releaseRoot 'SHA256SUMS.txt'
if (-not (Test-Path -LiteralPath $packagePath -PathType Leaf)) {
    throw "Unified release ZIP not found: $packagePath"
}
if (-not (Test-Path -LiteralPath $checksumPath -PathType Leaf)) {
    throw "Release checksum file not found: $checksumPath"
}

$releaseFiles = @(Get-ChildItem -LiteralPath $releaseRoot -File)
$unexpected = @($releaseFiles | Where-Object {
    $_.Name -cne $packageName -and $_.Name -cne 'SHA256SUMS.txt'
})
if ($unexpected.Count -gt 0) {
    throw "Unexpected release files: $($unexpected.Name -join ', ')"
}

& (Join-Path $PSScriptRoot 'check-release-checksums.ps1') `
    -ReleaseDirectory $releaseRoot `
    -ExpectedFiles @($packageName)

$package = Get-Item -LiteralPath $packagePath
if ($package.Length -le 0 -or $package.Length -gt 2GB) {
    throw "Release ZIP has an invalid size: $($package.Length) bytes"
}

$archive = [System.IO.Compression.ZipFile]::OpenRead($packagePath)
try {
    if ($archive.Entries.Count -gt 20000) {
        throw "Release ZIP contains too many entries: $($archive.Entries.Count)"
    }

    $paths = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    $archiveRoot = [System.IO.Path]::GetFileNameWithoutExtension($packageName)
    $productRoot = 'PrinterShareFixer-win-x64-requires-dotnet'
    $entryNames = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($entry in $archive.Entries) {
        if ([string]::IsNullOrEmpty($entry.FullName)) {
            continue
        }

        $path = $entry.FullName.Replace('\', '/')
        if ($path.StartsWith('/') -or $path -match '^[A-Za-z]:' -or @($path.Split('/') | Where-Object { $_ -eq '..' }).Count -gt 0) {
            throw "Unsafe archive path: $($entry.FullName)"
        }
        if (-not $paths.Add($path)) {
            throw "Duplicate archive path: $path"
        }

        if (-not $entry.FullName.EndsWith('/') -and -not $entry.FullName.EndsWith('\')) {
            $entryNames.Add($path) | Out-Null
        }
    }

    foreach ($required in @("$archiveRoot/$productRoot/PrinterShareFixer.exe", "$archiveRoot/$productRoot/psfix.cmd")) {
        if (-not $entryNames.Contains($required)) {
            throw "Release ZIP is missing required product file: $required"
        }
    }

    $topLevel = @($entryNames | ForEach-Object { ($_ -split '/')[0] } | Sort-Object -Unique)
    if ($topLevel.Count -ne 1 -or $topLevel[0] -ne $archiveRoot) {
        throw "Release ZIP must contain exactly one archive root named '$archiveRoot'."
    }
} finally {
    $archive.Dispose()
}

$hash = (Get-FileHash -LiteralPath $packagePath -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "Verified release candidate v$Version." -ForegroundColor Green
Write-Host "  asset: $packageName"
Write-Host "  bytes: $($package.Length)"
Write-Host "  sha256: $hash"
