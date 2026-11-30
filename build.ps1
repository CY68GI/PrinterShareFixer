<#
    Builds the unified WinUI + CLI product.
    All build output goes to the "build" folder, so "src" keeps source code only.
    Usage: powershell -ExecutionPolicy Bypass -File .\build.ps1 [-Configuration Release]

    Note: this file is intentionally ASCII-only, because Windows PowerShell 5.1
    reads .ps1 files without a BOM using the ANSI code page.
#>
param(
    [string]$Configuration = "Debug"
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

Write-Host "== Building unified product ==" -ForegroundColor Cyan
dotnet build "$root\src\PrinterShareFixer\PrinterShareFixer.csproj" -c $Configuration -r win-x64

$appDir = "$root\build\bin\PrinterShareFixer\$Configuration\net10.0-windows10.0.19041.0\win-x64"
Write-Host ""
Write-Host "Done. App: $appDir\PrinterShareFixer.exe" -ForegroundColor Green
Write-Host "CLI: $appDir\PrinterShareFixer.exe help" -ForegroundColor Green
Write-Host "The GUI starts unelevated and requests administrator rights when a repair starts." -ForegroundColor Yellow
Write-Host "Run .\package.ps1 to build the ready-to-copy release folder." -ForegroundColor Yellow
