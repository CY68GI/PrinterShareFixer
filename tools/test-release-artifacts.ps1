<#
    Deterministic self-test for creating and validating the release ZIP plus
    SHA256SUMS.txt without GitHub, signing keys or a full product build.
#>
param()

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
$temp = [System.IO.Path]::GetFullPath((Join-Path $tempRoot "psf-release-artifacts-$([guid]::NewGuid().ToString('N'))"))
if (-not $temp.StartsWith($tempRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw 'Release artifact test path escaped the operating system temp directory.'
}
New-Item -ItemType Directory -Path $temp | Out-Null

$version = '1.7.0'
$packageName = "PrinterShareFixer-$version-win-x64-requires-dotnet.zip"
$packagePath = Join-Path $temp $packageName
$archiveRoot = [System.IO.Path]::GetFileNameWithoutExtension($packageName)
$packageRoot = "PrinterShareFixer-win-x64-requires-dotnet"
$creator = Join-Path $PSScriptRoot 'create-release-checksums.ps1'
$checker = Join-Path $PSScriptRoot 'check-release-artifacts.ps1'

function Assert-Rejected([string]$Case) {
    $rejected = $false
    try {
        & $checker -ReleaseDirectory $temp -Version $version | Out-Null
    } catch {
        $rejected = $true
    }
    if (-not $rejected) { throw "Release artifact case was not rejected: $Case" }
}

try {
    $archive = [System.IO.Compression.ZipFile]::Open($packagePath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($path in @(
            "$archiveRoot/$packageRoot/PrinterShareFixer.exe",
            "$archiveRoot/$packageRoot/psfix.cmd",
            "$archiveRoot/$packageRoot/PrinterShareFixer.dll"
        )) {
            $entry = $archive.CreateEntry($path)
            $writer = [System.IO.StreamWriter]::new($entry.Open())
            try { $writer.Write("fixture:$path") } finally { $writer.Dispose() }
        }
    } finally {
        $archive.Dispose()
    }

    & $creator -ReleaseDirectory $temp -Version $version | Out-Null
    & $checker -ReleaseDirectory $temp -Version $version | Out-Null

    [System.IO.File]::WriteAllText((Join-Path $temp 'unexpected-metadata.json'), '{}')
    Assert-Rejected 'unexpected signing metadata'
    Remove-Item -LiteralPath (Join-Path $temp 'unexpected-metadata.json') -Force

    $bytes = [System.IO.File]::ReadAllBytes($packagePath)
    $bytes[0] = $bytes[0] -bxor 0xff
    [System.IO.File]::WriteAllBytes($packagePath, $bytes)
    Assert-Rejected 'checksum mismatch'

    Write-Host 'Release artifact self-test passed: valid candidate accepted; extra metadata and checksum mismatch rejected.' -ForegroundColor Green
} finally {
    if (Test-Path -LiteralPath $temp) {
        Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction Stop
    }
}
