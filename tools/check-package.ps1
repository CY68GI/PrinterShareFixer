[CmdletBinding()]
param(
    [string]$ProductDirectory = (Join-Path $PSScriptRoot '..\release\PrinterShareFixer-win-x64-requires-dotnet'),
    [switch]$RequireRuntimeGuide,
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'

# Keep the functional filename check readable by Windows PowerShell 5.1 even
# when this UTF-8-no-BOM file is parsed with the legacy ANSI code page.
$runtimeGuidePrefix = -join @(
    [char]0x8FD0, [char]0x884C, [char]0x524D, [char]0x5FC5, [char]0x8BFB
)

function Test-PackageLayout {
    param(
        [Parameter(Mandatory)][string]$Directory,
        [bool]$RuntimeGuideRequired
    )

    $errors = [System.Collections.Generic.List[string]]::new()
    if (-not (Test-Path -LiteralPath $Directory -PathType Container)) {
        $errors.Add("Product directory does not exist: $Directory")
    } else {
        $root = (Resolve-Path -LiteralPath $Directory).Path.TrimEnd('\')
        $primaryExecutables = @(Get-ChildItem -LiteralPath $root -Recurse -File -Filter 'PrinterShareFixer.exe')
        if ($primaryExecutables.Count -ne 1) {
            $errors.Add("Expected exactly one PrinterShareFixer.exe, found $($primaryExecutables.Count).")
        } elseif (-not [string]::Equals((Split-Path -Parent $primaryExecutables[0].FullName).TrimEnd('\'), $root, [StringComparison]::OrdinalIgnoreCase)) {
            $errors.Add('PrinterShareFixer.exe must be at the product directory root.')
        }

        $legacyCli = @(Get-ChildItem -LiteralPath $root -Recurse -File -Filter 'psfix.exe')
        if ($legacyCli.Count -gt 0) {
            $errors.Add('The product must not contain a separately built psfix.exe.')
        }

        if (-not (Test-Path -LiteralPath (Join-Path $root 'psfix.cmd') -PathType Leaf)) {
            $errors.Add('The product must contain psfix.cmd at its root.')
        }

        if ($RuntimeGuideRequired) {
            $runtimeGuide = @(Get-ChildItem -LiteralPath $root -File -Filter '*.txt' |
                Where-Object { $_.Name.StartsWith($runtimeGuidePrefix, [StringComparison]::Ordinal) })
            if ($runtimeGuide.Count -eq 0) {
                $errors.Add('The framework-dependent product must contain a runtime guide.')
            }
        }
    }

    if ($errors.Count -gt 0) {
        Write-Host 'Package layout check failed:' -ForegroundColor Red
        $errors | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
        return $false
    }

    Write-Host 'Package layout check passed: one primary exe, psfix.cmd, no psfix.exe.' -ForegroundColor Green
    return $true
}

if ($SelfTest) {
    $tempRoot = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) ("printer-share-fixer-package-" + [Guid]::NewGuid().ToString('N'))))
    $tempBase = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if (-not $tempRoot.StartsWith($tempBase, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to create package test fixture outside the temporary directory: $tempRoot"
    }

    New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $tempRoot 'PrinterShareFixer.exe') -Value 'fixture' -Encoding utf8
    Set-Content -LiteralPath (Join-Path $tempRoot 'psfix.cmd') -Value '@echo off' -Encoding utf8
    $runtimeGuideFixture = Join-Path $tempRoot ($runtimeGuidePrefix + '.txt')
    Set-Content -LiteralPath $runtimeGuideFixture -Value 'fixture' -Encoding utf8

    try {
        if (-not (Test-PackageLayout -Directory $tempRoot -RuntimeGuideRequired $true)) {
            throw 'Package self-test failed: a valid fixture was rejected.'
        }

        $extra = Join-Path $tempRoot 'extra'
        New-Item -ItemType Directory -Path $extra -Force | Out-Null
        Set-Content -LiteralPath (Join-Path $extra 'PrinterShareFixer.exe') -Value 'fixture' -Encoding utf8
        if (Test-PackageLayout -Directory $tempRoot -RuntimeGuideRequired $true) {
            throw 'Package self-test failed: a second primary executable was accepted.'
        }
        Remove-Item -LiteralPath $extra -Recurse -Force

        Remove-Item -LiteralPath $runtimeGuideFixture -Force
        if (Test-PackageLayout -Directory $tempRoot -RuntimeGuideRequired $true) {
            throw 'Package self-test failed: a missing runtime guide was accepted.'
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }

    Write-Host 'Package self-test passed: invalid layouts were rejected.' -ForegroundColor Green
    exit 0
}

if (-not (Test-PackageLayout -Directory $ProductDirectory -RuntimeGuideRequired $RequireRuntimeGuide.IsPresent)) {
    throw 'Package layout verification failed.'
}
