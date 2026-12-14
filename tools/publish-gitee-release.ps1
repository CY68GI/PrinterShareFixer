<#
    Publishes the already validated unified asset pair to a Gitee Release.
    The token is a release credential only; it is never an update trust key.
#>
[CmdletBinding()]
param(
    [string]$Tag = '',
    [string]$Version = '',
    [string]$ReleaseDirectory = (Join-Path $PSScriptRoot '..\release'),
    [string]$Repository = 'CY68EWZRY/PrinterShareFixer',
    [string]$Token = $env:GITEE_ACCESS_TOKEN,
    [string]$TargetCommitish = $env:GITHUB_SHA,
    [switch]$DryRun,
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

function Assert-ReleaseIdentity {
    param([string]$ExpectedTag, [string]$ExpectedVersion)

    if ($ExpectedTag -ne "v$ExpectedVersion") {
        throw "Gitee tag '$ExpectedTag' does not match product version 'v$ExpectedVersion'."
    }
    if ($ExpectedTag -notmatch '^v[0-9]+\.[0-9]+\.[0-9]+$' -or $ExpectedVersion -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$') {
        throw 'Gitee tag or product version is not a valid release identity.'
    }
    if ($Repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$') {
        throw "Invalid Gitee repository name: $Repository"
    }
}

function Get-ExpectedAssets {
    param([string]$ExpectedVersion)

    return @(
        "PrinterShareFixer-$ExpectedVersion-win-x64-requires-dotnet.zip"
        'SHA256SUMS.txt'
    )
}

function Get-AttachmentName {
    param($Asset)
    if ($null -eq $Asset) { return '' }
    return [string]$Asset.name
}

function Get-AttachmentId {
    param($Asset)
    if ($null -eq $Asset) { return 0L }
    $value = 0L
    [void][int64]::TryParse([string]$Asset.id, [ref]$value)
    return $value
}

function Get-PublishPlan {
    param($Release, [string[]]$ExpectedAssets)

    $attachments = @()
    if ($null -ne $Release -and $null -ne $Release.assets) {
        $attachments = @($Release.assets)
    }

    $remove = [System.Collections.Generic.List[object]]::new()
    foreach ($attachment in $attachments) {
        $name = Get-AttachmentName $attachment
        if ($name -and $name -in $ExpectedAssets) {
            $id = Get-AttachmentId $attachment
            if ($id -le 0) {
                throw "Gitee attachment '$name' has no attachment id."
            }
            $remove.Add($attachment)
        }
    }

    return [pscustomobject]@{
        Exists = $null -ne $Release
        Remove = @($remove)
        Upload = @($ExpectedAssets)
    }
}

function Invoke-PublicGiteeJson {
    param([string]$Uri)

    $response = Invoke-WebRequest `
        -Method Get `
        -Uri $Uri `
        -Headers @{ 'User-Agent' = "PrinterShareFixer-gitee-publisher/$Version" } `
        -UseBasicParsing `
        -MaximumRedirection 5 `
        -SkipHttpErrorCheck
    if ($response.StatusCode -eq 404) {
        return $null
    }
    if ($response.StatusCode -lt 200 -or $response.StatusCode -ge 300) {
        throw "Gitee metadata request failed with HTTP $($response.StatusCode)."
    }

    try {
        return ($response.Content | ConvertFrom-Json)
    } catch {
        throw 'Gitee returned invalid JSON.'
    }
}

function Invoke-GiteeMutation {
    param(
        [string]$Method,
        [string]$Uri,
        [hashtable]$Fields
    )

    $form = @{ access_token = $Token }
    foreach ($key in $Fields.Keys) {
        $form[$key] = $Fields[$key]
    }

    try {
        if ($Method -eq 'Delete') {
            return Invoke-RestMethod `
                -Method Delete `
                -Uri $Uri `
                -Body @{ access_token = $Token } `
                -ContentType 'application/x-www-form-urlencoded' `
                -ErrorAction Stop
        }

        return Invoke-RestMethod `
            -Method $Method `
            -Uri $Uri `
            -Form $form `
            -ErrorAction Stop
    }
    catch {
        throw "Gitee $Method request failed. Check GITEE_ACCESS_TOKEN and repository permissions."
    }
}

if ($SelfTest) {
    $expected = Get-ExpectedAssets -ExpectedVersion '1.8.0'
    $missing = Get-PublishPlan -Release $null -ExpectedAssets $expected
    if ($missing.Exists -or $missing.Remove.Count -ne 0 -or $missing.Upload.Count -ne 2) {
        throw 'Gitee publish self-test failed for a missing release.'
    }

    $existing = [pscustomobject]@{
        tag_name = 'v1.8.0'
        id = 42
        assets = @(
            [pscustomobject]@{ id = 7; name = 'PrinterShareFixer-1.8.0-win-x64-requires-dotnet.zip' },
            [pscustomobject]@{ id = 8; name = 'SHA256SUMS.txt' },
            [pscustomobject]@{ id = 9; name = 'old-asset.zip' }
        )
    }
    $plan = Get-PublishPlan -Release $existing -ExpectedAssets $expected
    if (-not $plan.Exists -or $plan.Remove.Count -ne 2 -or $plan.Remove[0].id -notin @(7, 8)) {
        throw 'Gitee publish self-test failed for stale expected-attachment selection.'
    }

    Assert-ReleaseIdentity -ExpectedTag 'v1.8.0' -ExpectedVersion '1.8.0'
    Write-Host 'Gitee publish self-test passed: create, stale removal and exact asset plan verified.'
    exit 0
}

Assert-ReleaseIdentity -ExpectedTag $Tag -ExpectedVersion $Version
if ([string]::IsNullOrWhiteSpace($Token)) {
    throw 'GITEE_ACCESS_TOKEN is required for Gitee publication.'
}
if ([string]::IsNullOrWhiteSpace($TargetCommitish)) {
    throw 'TargetCommitish is required for Gitee publication.'
}

$releaseRoot = [System.IO.Path]::GetFullPath($ReleaseDirectory)
& (Join-Path $PSScriptRoot 'check-release-artifacts.ps1') `
    -ReleaseDirectory $releaseRoot `
    -Version $Version

$expectedAssets = Get-ExpectedAssets -ExpectedVersion $Version
$apiRoot = "https://gitee.com/api/v5/repos/$Repository"
$tagPath = [Uri]::EscapeDataString($Tag)
$releaseUri = "$apiRoot/releases/tags/$tagPath"
$release = Invoke-PublicGiteeJson -Uri $releaseUri

if ($DryRun) {
    $plan = Get-PublishPlan -Release $release -ExpectedAssets $expectedAssets
    Write-Host "Gitee dry run: release=$($plan.Exists), stale=$($plan.Remove.Count), upload=$($plan.Upload -join ', ')"
    exit 0
}

if ($null -eq $release) {
    $body = "PrinterShareFixer $Tag"
    $created = Invoke-GiteeMutation -Method Post -Uri "$apiRoot/releases" -Fields @{
        tag_name = $Tag
        name = $Tag
        body = $body
        target_commitish = $TargetCommitish
        prerelease = 'false'
    }
    $release = $created
}
else {
    if ([string]$release.tag_name -ne $Tag) {
        throw "Gitee release tag mismatch: expected '$Tag', received '$($release.tag_name)'."
    }
    [void](Invoke-GiteeMutation -Method Patch -Uri "$apiRoot/releases/$($release.id)" -Fields @{
        tag_name = $Tag
        name = $Tag
        body = "PrinterShareFixer $Tag"
        target_commitish = $TargetCommitish
        prerelease = 'false'
    })
}

$release = Invoke-PublicGiteeJson -Uri $releaseUri
if ($null -eq $release -or [string]::IsNullOrWhiteSpace([string]$release.id)) {
    throw 'Gitee release could not be read after creation/update.'
}

$plan = Get-PublishPlan -Release $release -ExpectedAssets $expectedAssets
foreach ($attachment in $plan.Remove) {
    $id = Get-AttachmentId $attachment
    [void](Invoke-GiteeMutation -Method Delete -Uri "$apiRoot/releases/$($release.id)/attach_files/$id" -Fields @{})
}

foreach ($name in $expectedAssets) {
    $path = Join-Path $releaseRoot $name
    $file = Get-Item -LiteralPath $path
    $uploaded = Invoke-GiteeMutation -Method Post -Uri "$apiRoot/releases/$($release.id)/attach_files" -Fields @{
        file = $file
    }
    if ($null -eq $uploaded -or [string]$uploaded.name -ne $name) {
        throw "Gitee attachment upload did not return the expected filename: $name"
    }
}

Write-Host "Published Gitee Release $Tag with $($expectedAssets.Count) asset(s)."
