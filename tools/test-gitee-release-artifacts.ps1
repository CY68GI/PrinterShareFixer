<#
    Deterministic self-tests for the Gitee publication and verifier scripts.
#>
param()

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$publisher = Join-Path $PSScriptRoot 'publish-gitee-release.ps1'
$verifier = Join-Path $PSScriptRoot 'verify-gitee-release.ps1'

& $publisher -SelfTest
& $verifier -SelfTest

Write-Host 'Gitee release artifact self-tests passed.' -ForegroundColor Green
