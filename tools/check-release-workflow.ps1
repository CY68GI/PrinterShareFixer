<#
    Static guard for the GitHub-only, unsigned release pipeline.
#>
param(
    [string]$WorkflowPath = (Join-Path $PSScriptRoot '..\.github\workflows\build.yml')
)

$ErrorActionPreference = 'Stop'

$workflowPath = [System.IO.Path]::GetFullPath($WorkflowPath)
if (-not (Test-Path -LiteralPath $workflowPath -PathType Leaf)) {
    throw "Release workflow not found: $workflowPath"
}
$workflow = Get-Content -LiteralPath $workflowPath -Raw -Encoding UTF8

$forbidden = [ordered]@{
    'update signing secret' = ('PSF_UPDATE_' + 'SIGNING')
    'configured repository secret' = '\bsecrets\.'
    'signed update manifest' = ('latest' + '\.json')
    'update public key' = ('update' + '-public-keys')
    'update mirror source' = ('PSF_UPDATE_' + 'MIRROR')
    'code signing tool' = '(?i)\bsigntool\b|PSF_CODESIGN'
}
foreach ($entry in $forbidden.GetEnumerator()) {
    if ($workflow -match $entry.Value) {
        throw "Release workflow still references forbidden $($entry.Key)."
    }
}

$publishIndex = $workflow.IndexOf("`n  publish:", [System.StringComparison]::Ordinal)
if ($publishIndex -lt 0) {
    throw 'Release workflow is missing the tag-only publish job.'
}
$buildJob = $workflow.Substring(0, $publishIndex)
$publishJob = $workflow.Substring($publishIndex)

if ($buildJob -match '(?m)^ {4}permissions:[ \t]*\r?\n {6}contents:[ \t]*write[ \t]*$') {
    throw 'The build job must not receive contents write permission.'
}
if ($publishJob -notmatch '(?m)^ {4}permissions:[ \t]*\r?\n {6}contents:[ \t]*write[ \t]*$') {
    throw 'The publish job must receive contents write permission.'
}

foreach ($required in @(
    'tools/test-release-artifacts.ps1',
    'release/*.zip',
    'release/SHA256SUMS.txt',
    'tools/verify-github-release.ps1',
    'gh release create',
    'gh release upload'
)) {
    if (-not $workflow.Contains($required)) {
        throw "Release workflow is missing required step or asset: $required"
    }
}

Write-Host 'Release workflow check passed: GitHub-only assets, no signing/custom secrets, write access limited to publish.' -ForegroundColor Green
