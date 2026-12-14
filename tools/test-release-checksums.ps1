<#
    Deterministic self-test for exact SHA256SUMS.txt validation.
#>
param()

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$temp = Join-Path ([System.IO.Path]::GetTempPath()) "psf-checksums-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $temp | Out-Null
$expected = @(
    'PrinterShareFixer-1.7.0-win-x64.zip'
    'PrinterShareFixer-1.7.0-win-x64-requires-dotnet.zip'
)
foreach ($name in $expected) {
    [System.IO.File]::WriteAllText((Join-Path $temp $name), "content-$name")
}
$checker = Join-Path $PSScriptRoot 'check-release-checksums.ps1'

function Write-Checksums([string[]]$Names, [switch]$DuplicateFirst, [string[]]$ExtraLines = @()) {
    $lines = foreach ($name in $Names) {
        $hash = (Get-FileHash -LiteralPath (Join-Path $temp $name) -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $name"
    }
    if ($DuplicateFirst -and $Names.Count -gt 0) {
        $lines = @($lines[0]) + @($lines)
    }
    $lines = @($lines) + @($ExtraLines)
    [System.IO.File]::WriteAllText(
        (Join-Path $temp 'SHA256SUMS.txt'),
        (($lines -join "`n") + "`n"),
        [System.Text.UTF8Encoding]::new($false))
}

function Assert-Rejected([string]$Case) {
    $rejected = $false
    try {
        & $checker -ReleaseDirectory $temp -ExpectedFiles $expected | Out-Null
    } catch {
        $rejected = $true
    }
    if (-not $rejected) { throw "Checksum case was not rejected: $Case" }
}

try {
    Write-Checksums $expected
    & $checker -ReleaseDirectory $temp -ExpectedFiles $expected | Out-Null

    [System.IO.File]::WriteAllText((Join-Path $temp 'SHA256SUMS.txt'), '')
    Assert-Rejected 'empty'

    Write-Checksums @($expected[0])
    Assert-Rejected 'missing'

    Write-Checksums $expected -DuplicateFirst
    Assert-Rejected 'duplicate'

    Write-Checksums $expected -ExtraLines @(('0' * 64) + '  unknown.zip')
    Assert-Rejected 'unknown'

    Write-Checksums $expected -ExtraLines @('not-a-checksum  malformed.zip')
    Assert-Rejected 'malformed'

    Write-Checksums $expected
    $badHash = 'f' * 64
    $lines = Get-Content -LiteralPath (Join-Path $temp 'SHA256SUMS.txt') -Raw
    $lines = [regex]::Replace($lines, '^[A-Fa-f0-9]{64}', $badHash, 1)
    [System.IO.File]::WriteAllText(
        (Join-Path $temp 'SHA256SUMS.txt'),
        $lines,
        [System.Text.UTF8Encoding]::new($false))
    Assert-Rejected 'mismatch'

    Write-Host 'SHA256SUMS self-test passed: valid accepted; empty, missing, duplicate, unknown, malformed and mismatched rejected.' -ForegroundColor Green
} finally {
    if (Test-Path -LiteralPath $temp) {
        Remove-Item -LiteralPath $temp -Recurse -Force
    }
}
