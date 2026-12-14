<#
    Static guard for the GitHub/Gitee, unsigned release pipeline.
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
    'signed update manifest' = ('latest' + '\.json')
    'update public key' = ('update' + '-public-keys')
    'update mirror source' = ('PSF_UPDATE_' + 'MIRROR')
    'code signing tool' = '(?i)\bsigntool\b|PSF_CODESIGN'
}

$secretNames = [regex]::Matches($workflow, '\bsecrets\.([A-Za-z0-9_]+)') |
    ForEach-Object { $_.Groups[1].Value } |
    Sort-Object -Unique
$unexpectedSecrets = @($secretNames | Where-Object { $_ -ne 'GITEE_ACCESS_TOKEN' })
if ($unexpectedSecrets.Count -gt 0) {
    throw "Release workflow references unexpected secret(s): $($unexpectedSecrets -join ', ')"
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

if ($buildJob -match '(?m)^ {4}permissions:[ \t]*\r?\n {6}contents:[ \t]*write[ \t]*\r?$') {
    throw 'The build job must not receive contents write permission.'
}
if ($publishJob -notmatch '(?m)^ {4}permissions:[ \t]*\r?\n {6}contents:[ \t]*write[ \t]*\r?$') {
    throw 'The publish job must receive contents write permission.'
}

foreach ($required in @(
    'tools/test-release-artifacts.ps1',
    'release/*.zip',
    'release/SHA256SUMS.txt',
    'tools/test-gitee-release-artifacts.ps1',
    'tools/publish-gitee-release.ps1',
    'tools/verify-gitee-release.ps1',
    'GITEE_ACCESS_TOKEN',
    'tools/verify-github-release.ps1',
    'gh release create',
    'gh release upload'
)) {
    if (-not $workflow.Contains($required)) {
        throw "Release workflow is missing required step or asset: $required"
    }
}

Write-Host 'Release workflow check passed: GitHub/Gitee assets, no update-signing secrets, write access limited to publish.' -ForegroundColor Green
