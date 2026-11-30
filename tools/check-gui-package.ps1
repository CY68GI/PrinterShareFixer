[CmdletBinding()]
param(
    [string]$ProductDirectory = (Join-Path $PSScriptRoot '..\release\PrinterShareFixer-win-x64-requires-dotnet'),
    [string]$ManifestPath = (Join-Path $PSScriptRoot '..\src\PrinterShareFixer\UI\app.manifest'),
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'

function Get-PeSubsystem {
    param([Parameter(Mandatory)][string]$Path)

    $bytes = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Path).Path)
    if ($bytes.Length -lt 256 -or [BitConverter]::ToUInt16($bytes, 0) -ne 0x5A4D) {
        throw "Not a valid PE file: $Path"
    }

    $peOffset = [BitConverter]::ToInt32($bytes, 0x3C)
    if ($peOffset -lt 0 -or $peOffset + 96 -gt $bytes.Length) {
        throw "Invalid PE header offset: $Path"
    }

    if ([BitConverter]::ToUInt32($bytes, $peOffset) -ne 0x00004550) {
        throw "Invalid PE signature: $Path"
    }

    return [BitConverter]::ToUInt16($bytes, $peOffset + 24 + 68)
}

function Test-GuiPackageLayout {
    param(
        [Parameter(Mandatory)][string]$ProductRoot,
        [Parameter(Mandatory)][string]$AppManifest
    )

    $errors = [System.Collections.Generic.List[string]]::new()
    if (-not (Test-Path -LiteralPath $ProductRoot -PathType Container)) {
        $errors.Add("Product directory does not exist: $ProductRoot")
    } else {
        $exe = Join-Path $ProductRoot 'PrinterShareFixer.exe'
        if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
            $errors.Add('PrinterShareFixer.exe is missing.')
        } else {
            try {
                $subsystem = Get-PeSubsystem -Path $exe
                if ($subsystem -ne 2) {
                    $errors.Add("PrinterShareFixer.exe PE subsystem is $subsystem; expected Windows GUI subsystem 2.")
                }
            } catch {
                $errors.Add($_.Exception.Message)
            }
        }

        foreach ($file in @('PrinterShareFixer.dll', 'PrinterShareFixer.runtimeconfig.json')) {
            if (-not (Test-Path -LiteralPath (Join-Path $ProductRoot $file) -PathType Leaf)) {
                $errors.Add("Product runtime file is missing: $file")
            }
        }

        foreach ($asset in @('Assets\app.ico', 'Assets\app-icon.png')) {
            if (-not (Test-Path -LiteralPath (Join-Path $ProductRoot $asset) -PathType Leaf)) {
                $errors.Add("GUI asset is missing: $asset")
            }
        }
    }

    if (-not (Test-Path -LiteralPath $AppManifest -PathType Leaf)) {
        $errors.Add("Application manifest is missing: $AppManifest")
    } else {
        try {
            [xml]$manifest = Get-Content -LiteralPath $AppManifest -Raw -Encoding UTF8
            $level = @($manifest.SelectNodes('//*[local-name()="requestedExecutionLevel"]'))[0].level
            if ($level -ne 'asInvoker') {
                $errors.Add("Application manifest requests '$level'; expected 'asInvoker'.")
            }
        } catch {
            $errors.Add("Application manifest could not be parsed: $($_.Exception.Message)")
        }
    }

    if ($errors.Count -gt 0) {
        Write-Host 'GUI package check failed:' -ForegroundColor Red
        $errors | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
        return $false
    }

    Write-Host 'GUI package check passed: WinExe subsystem, asInvoker manifest, and assets are valid.' -ForegroundColor Green
    return $true
}

if ($SelfTest) {
    $tempRoot = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) ("printer-share-fixer-gui-" + [Guid]::NewGuid().ToString('N'))))
    $tempBase = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if (-not $tempRoot.StartsWith($tempBase, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to create GUI test fixture outside the temporary directory: $tempRoot"
    }

    New-Item -ItemType Directory -Path (Join-Path $tempRoot 'product\Assets') -Force | Out-Null
    $pe = New-Object byte[] 512
    [BitConverter]::GetBytes([UInt16]0x5A4D).CopyTo($pe, 0)
    [BitConverter]::GetBytes([Int32]0x80).CopyTo($pe, 0x3C)
    [BitConverter]::GetBytes([UInt32]0x00004550).CopyTo($pe, 0x80)
    [BitConverter]::GetBytes([UInt16]2).CopyTo($pe, 0x80 + 24 + 68)
    [IO.File]::WriteAllBytes((Join-Path $tempRoot 'product\PrinterShareFixer.exe'), $pe)
    Set-Content -LiteralPath (Join-Path $tempRoot 'product\PrinterShareFixer.dll') -Value 'fixture' -Encoding utf8
    Set-Content -LiteralPath (Join-Path $tempRoot 'product\PrinterShareFixer.runtimeconfig.json') -Value '{}' -Encoding utf8
    Set-Content -LiteralPath (Join-Path $tempRoot 'product\Assets\app.ico') -Value 'fixture' -Encoding utf8
    Set-Content -LiteralPath (Join-Path $tempRoot 'product\Assets\app-icon.png') -Value 'fixture' -Encoding utf8
    Set-Content -LiteralPath (Join-Path $tempRoot 'app.manifest') -Value '<assembly><trustInfo><security><requestedPrivileges><requestedExecutionLevel level="asInvoker" /></requestedPrivileges></security></trustInfo></assembly>' -Encoding utf8

    try {
        if (-not (Test-GuiPackageLayout -ProductRoot (Join-Path $tempRoot 'product') -AppManifest (Join-Path $tempRoot 'app.manifest'))) {
            throw 'GUI package self-test failed: valid fixture was rejected.'
        }

        [BitConverter]::GetBytes([UInt16]3).CopyTo($pe, 0x80 + 24 + 68)
        [IO.File]::WriteAllBytes((Join-Path $tempRoot 'product\PrinterShareFixer.exe'), $pe)
        if (Test-GuiPackageLayout -ProductRoot (Join-Path $tempRoot 'product') -AppManifest (Join-Path $tempRoot 'app.manifest')) {
            throw 'GUI package self-test failed: console subsystem was accepted.'
        }

        [BitConverter]::GetBytes([UInt16]2).CopyTo($pe, 0x80 + 24 + 68)
        [IO.File]::WriteAllBytes((Join-Path $tempRoot 'product\PrinterShareFixer.exe'), $pe)
        Remove-Item -LiteralPath (Join-Path $tempRoot 'product\Assets\app-icon.png') -Force
        if (Test-GuiPackageLayout -ProductRoot (Join-Path $tempRoot 'product') -AppManifest (Join-Path $tempRoot 'app.manifest')) {
            throw 'GUI package self-test failed: missing asset was accepted.'
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force
        }
    }

    Write-Host 'GUI package self-test passed: invalid subsystem and missing assets were rejected.' -ForegroundColor Green
    exit 0
}

if (-not (Test-GuiPackageLayout -ProductRoot $ProductDirectory -AppManifest $ManifestPath)) {
    throw 'GUI package verification failed.'
}
