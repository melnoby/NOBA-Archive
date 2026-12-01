[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PayloadPath,
    [Parameter(Mandatory)][string]$RepositoryRoot
)

$ErrorActionPreference = 'Stop'
$PayloadPath = (Resolve-Path -LiteralPath $PayloadPath).Path
$RepositoryRoot = (Resolve-Path -LiteralPath $RepositoryRoot).Path
$assetsPath = Join-Path $RepositoryRoot 'src\NOBA.Archive.App\obj\project.assets.json'
if (-not (Test-Path -LiteralPath $assetsPath -PathType Leaf)) {
    throw "Resolved NuGet assets are missing: $assetsPath"
}
$assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json
$packageRoots = @($assets.packageFolders.PSObject.Properties.Name)
if ($packageRoots.Count -eq 0) { throw 'The app project has no resolved NuGet package folder.' }
$packageRoot = $packageRoots[0]

$packageMap = @{}
foreach ($depsName in @(
    'NOBA.Archive.App.deps.json',
    'noba-ar.deps.json',
    'NOBA.Archive.ShellBridge.deps.json'
)) {
    $depsPath = Join-Path $PayloadPath $depsName
    if (-not (Test-Path -LiteralPath $depsPath -PathType Leaf)) {
        throw "Cannot inventory runtime dependencies; missing $depsName"
    }
    $deps = Get-Content -LiteralPath $depsPath -Raw | ConvertFrom-Json
    foreach ($property in $deps.libraries.PSObject.Properties) {
        if ($property.Value.type -ne 'package') { continue }
        $parts = $property.Name.Split('/', 2)
        if ($parts.Count -ne 2) { throw "Unexpected package identity: $($property.Name)" }
        $packageMap[$property.Name.ToLowerInvariant()] = [pscustomobject]@{
            Id = $parts[0]
            Version = $parts[1]
            RelativePath = [string]$property.Value.path
            Kind = 'NuGet runtime dependency'
        }
    }
}

$runtimeConfigPath = Join-Path $PayloadPath 'NOBA.Archive.App.runtimeconfig.json'
$runtimeConfig = Get-Content -LiteralPath $runtimeConfigPath -Raw | ConvertFrom-Json
$frameworks = @($runtimeConfig.runtimeOptions.includedFrameworks | Where-Object { $_.name -eq 'Microsoft.NETCore.App' })
if ($frameworks.Count -ne 1) { throw 'Expected exactly one bundled Microsoft.NETCore.App framework.' }
$runtimeVersion = [string]$frameworks[0].version
$runtimeId = 'Microsoft.NETCore.App.Runtime.win-x64'
$runtimeRelativePath = "microsoft.netcore.app.runtime.win-x64/$runtimeVersion"
$packageMap["$runtimeId/$runtimeVersion".ToLowerInvariant()] = [pscustomobject]@{
    Id = $runtimeId
    Version = $runtimeVersion
    RelativePath = $runtimeRelativePath
    Kind = 'Self-contained .NET runtime'
}

$noticeRoot = Join-Path $PayloadPath 'ThirdPartyNotices'
New-Item -ItemType Directory -Path $noticeRoot -Force | Out-Null
$records = [System.Collections.Generic.List[string]]::new()
$legalFilePattern = '^(LICENSE|LICENCE|NOTICE|THIRD[-.]PARTY[-.]NOTICES)(\..*)?$'
foreach ($key in ($packageMap.Keys | Sort-Object)) {
    $package = $packageMap[$key]
    $sourceRoot = Join-Path $packageRoot ($package.RelativePath -replace '/', '\')
    if (-not (Test-Path -LiteralPath $sourceRoot -PathType Container)) {
        throw "Package source missing for $($package.Id) $($package.Version): $sourceRoot"
    }

    $nuspec = Get-ChildItem -LiteralPath $sourceRoot -File -Filter '*.nuspec' | Select-Object -First 1
    $licenseExpression = ''
    $licenseFile = ''
    $licenseUrl = ''
    if ($nuspec) {
        [xml]$spec = Get-Content -LiteralPath $nuspec.FullName -Raw
        $licenseNode = $spec.package.metadata.license
        if ($licenseNode) {
            $licenseType = [string]$licenseNode.type
            if ($licenseType -eq 'file') { $licenseFile = [string]$licenseNode.InnerText }
            else { $licenseExpression = [string]$licenseNode.InnerText }
        }
        $licenseUrl = [string]$spec.package.metadata.licenseUrl
    }
    if (-not $licenseExpression -and -not $licenseFile -and -not $licenseUrl) {
        throw "Package has no license metadata: $($package.Id) $($package.Version)"
    }
    if ($licenseFile -and -not (Test-Path -LiteralPath (Join-Path $sourceRoot $licenseFile) -PathType Leaf)) {
        throw "Declared package license file is missing: $($package.Id) $licenseFile"
    }

    $packageFiles = @(Get-ChildItem -LiteralPath $sourceRoot -File -Recurse | Where-Object { $_.Name -match $legalFilePattern })
    if ($licenseFile -and $packageFiles.Count -eq 0) {
        throw "Declared package license was not discovered for copy: $($package.Id) $licenseFile"
    }
    $relativeNoticeFiles = [System.Collections.Generic.List[string]]::new()
    $destinationRoot = Join-Path (Join-Path $noticeRoot $package.Id) $package.Version
    foreach ($file in $packageFiles) {
        $relative = $file.FullName.Substring($sourceRoot.Length).TrimStart('\', '/')
        $destination = Join-Path $destinationRoot $relative
        $destinationDirectory = Split-Path -Parent $destination
        New-Item -ItemType Directory -Path $destinationDirectory -Force | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
        $relativeNoticeFiles.Add(('ThirdPartyNotices/{0}/{1}/{2}' -f $package.Id, $package.Version, ($relative -replace '\\', '/')))
    }

    $licenseDescription = if ($licenseExpression) { $licenseExpression } elseif ($licenseFile) { "license text in $licenseFile" } else { $licenseUrl }
    $filesDescription = if ($relativeNoticeFiles.Count -gt 0) { $relativeNoticeFiles -join '; ' } else { 'package declares SPDX/URL metadata; no separate legal text file is distributed' }
    $records.Add(('- **{0} {1}** ({2}): {3}. Files: {4}.' -f $package.Id, $package.Version, $package.Kind, $licenseDescription, $filesDescription))
}

$document = @(
    '# Third-party notices',
    '',
    'This release payload contains the third-party components listed below. Their license files and notices are included under `ThirdPartyNotices/` when the upstream package supplies them. The 7-Zip library license is included separately as `LICENSE-7zip.txt` and its exact binary is recorded in `native-manifest.json`.',
    '',
    'This document covers upstream components only. It does not state distribution terms for NOBA Archive code, brand artwork, or documentation; those product terms are maintained separately by the project owner.',
    '',
    '## Managed runtime and package dependencies',
    ''
) + @($records.ToArray()) + @('', '## Native component', '', '- **7-Zip 26.05**: LGPL-2.1-or-later with BSD-2-Clause/BSD-3-Clause components and the unRAR restriction. See `LICENSE-7zip.txt` and `native-manifest.json`.', '')
$noticePath = Join-Path $PayloadPath 'ThirdPartyNotices.md'
[System.IO.File]::WriteAllText($noticePath, ($document -join "`r`n"), [System.Text.UTF8Encoding]::new($false))
Write-Output "Third-party notices copied for $($packageMap.Count) shipped managed/runtime packages: $noticePath"
