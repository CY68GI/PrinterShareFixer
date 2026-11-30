[CmdletBinding()]
param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '..\src\PrinterShareFixer'),
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'

function Invoke-ArchitectureCheck {
    param([Parameter(Mandatory)][string]$Root)

    $resolvedRoot = (Resolve-Path -LiteralPath $Root).Path
    $rules = @(
        @{
            Name = 'Core must not reference WinUI or App'
            Directory = Join-Path $resolvedRoot 'Core'
            Pattern = '(?i)\b(Microsoft\.UI\.(Xaml|Dispatching)|PrinterShareFixer\.App)\b'
        },
        @{
            Name = 'Cli must not reference WinUI or App'
            Directory = Join-Path $resolvedRoot 'Cli'
            Pattern = '(?i)\b(Microsoft\.UI\.(Xaml|Dispatching)|PrinterShareFixer\.App)\b'
        },
        @{
            Name = 'UI must not reference Cli'
            Directory = Join-Path $resolvedRoot 'UI'
            Pattern = '(?i)\bPrinterShareFixer\.Cli\b'
        }
    )

    $violations = [System.Collections.Generic.List[string]]::new()
    foreach ($rule in $rules) {
        if (-not (Test-Path -LiteralPath $rule.Directory)) {
            continue
        }

        foreach ($file in Get-ChildItem -LiteralPath $rule.Directory -Recurse -File -Filter '*.cs') {
            $lineNumber = 0
            foreach ($line in Get-Content -LiteralPath $file.FullName) {
                $lineNumber++
                if ($line -match $rule.Pattern) {
                    $relative = [IO.Path]::GetRelativePath($resolvedRoot, $file.FullName)
                    $violations.Add("${relative}:${lineNumber}: $($rule.Name)")
                }
            }
        }
    }

    if ($violations.Count -gt 0) {
        Write-Host 'Architecture check failed:' -ForegroundColor Red
        $violations | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
        return $false
    }

    Write-Host 'Architecture check passed: Core/Cli have no UI references and UI has no Cli references.' -ForegroundColor Green
    return $true
}

if ($SelfTest) {
    $tempRoot = Join-Path ([IO.Path]::GetTempPath()) ("printer-share-fixer-architecture-" + [Guid]::NewGuid().ToString('N'))
    $tempRoot = [IO.Path]::GetFullPath($tempRoot)
    $tempBase = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if (-not $tempRoot.StartsWith($tempBase, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to create architecture test fixture outside the temporary directory: $tempRoot"
    }

    New-Item -ItemType Directory -Path (Join-Path $tempRoot 'Core') -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $tempRoot 'Core\Violation.cs') -Value 'using Microsoft.UI.Xaml;' -Encoding utf8

    try {
        if (Invoke-ArchitectureCheck -Root $tempRoot) {
            throw 'Architecture self-test failed: a synthetic UI reference in Core was not detected.'
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }

    Write-Host 'Architecture self-test passed: synthetic violation was rejected.' -ForegroundColor Green
    exit 0
}

if (-not (Invoke-ArchitectureCheck -Root $ProjectRoot)) {
    exit 1
}
