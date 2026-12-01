#Requires -Version 5.1
<#
.SYNOPSIS
    Builds and signs the NOBA Archive sparse Explorer MSIX without registering or installing it.
.DESCRIPTION
    This package-only path is useful on machines where AppX deployment is blocked by policy. It
    reads an exact signing certificate from CurrentUser\My, generates the sparse manifest from the
    product CLI, packs only the manifest and its official logos, signs the package, and verifies the
    signature. It never writes policy, certificate stores, AppX registration, or Explorer state.
.PARAMETER PayloadPath
    The already-built self-contained x64 payload used as the sparse package's external location.
.PARAMETER CertificateThumbprint
    Exact certificate in CurrentUser\My to sign with. The private key must be available to this user.
.PARAMETER OutputPath
    New MSIX output path. Existing files are never overwritten.
.PARAMETER PackageVersion
    Four-part MSIX identity version. Increase it for every upgrade; MSIX rejects an update whose
    identity version is not higher than the installed package. Defaults to the current 0.5.0.0.
.EXAMPLE
    .\scripts\build-sparse-package.ps1 -PayloadPath .\artifacts\app-v4-... `
        -CertificateThumbprint 4667CF449E6A92387DB662C2BB5A10570BBEABB3 -PackageVersion 0.5.1.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$PayloadPath,
    [Parameter(Mandatory)][ValidatePattern('^[A-Fa-f0-9]{40}$')][string]$CertificateThumbprint,
    [ValidatePattern('^\d{1,5}(\.\d{1,5}){3}$')][string]$PackageVersion = '0.5.0.0',
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
$versionParts = @($PackageVersion.Split('.') | ForEach-Object { [int]$_ })
if ($versionParts.Count -ne 4 -or @($versionParts | Where-Object { $_ -gt 65535 }).Count -gt 0) {
    throw 'PackageVersion must have four numeric components, each from 0 through 65535.'
}
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$PayloadPath = (Resolve-Path -LiteralPath $PayloadPath).Path
if (-not (Test-Path -LiteralPath $PayloadPath -PathType Container)) {
    throw "Payload directory not found: $PayloadPath"
}

$requiredPayload = @(
    'noba-ar.exe',
    'NOBA.Archive.App.exe',
    'NOBA.Archive.ShellAdapter.dll',
    'NOBA.Archive.ShellBridge.dll',
    'NOBA.Archive.ShellBridge.runtimeconfig.json',
    'hostfxr.dll',
    '7z.dll',
    'LICENSE-7zip.txt',
    'native-manifest.json',
    'ThirdPartyNotices.md',
    'bom.cdx.json'
)
foreach ($name in $requiredPayload) {
    if (-not (Test-Path -LiteralPath (Join-Path $PayloadPath $name) -PathType Leaf)) {
        throw "Payload is incomplete; required file missing: $name"
    }
}

$bridgeRuntimeConfig = Get-Content -LiteralPath (Join-Path $PayloadPath 'NOBA.Archive.ShellBridge.runtimeconfig.json') -Raw | ConvertFrom-Json
if ($null -eq $bridgeRuntimeConfig.runtimeOptions.framework -or
    $bridgeRuntimeConfig.runtimeOptions.framework.name -ne 'Microsoft.NETCore.App') {
    throw 'ShellBridge runtimeconfig must resolve against the payload-local shared runtime.'
}
$sharedFrameworkRoot = Join-Path $PayloadPath 'shared\Microsoft.NETCore.App'
$sharedFrameworks = @(Get-ChildItem -LiteralPath $sharedFrameworkRoot -Directory -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match '^10\.0\.' })
if ($sharedFrameworks.Count -eq 0) {
    throw 'The external payload is missing its bundled .NET 10 shared runtime.'
}

$store = [System.Security.Cryptography.X509Certificates.X509Store]::new(
    'My', [System.Security.Cryptography.X509Certificates.StoreLocation]::CurrentUser)
try {
    $store.Open([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadOnly)
    $certificates = @($store.Certificates | Where-Object {
        $_.Thumbprint -eq $CertificateThumbprint -and $_.HasPrivateKey
    })
} finally {
    $store.Close()
}
if ($certificates.Count -ne 1) {
    throw "The exact certificate with a private key was not found in CurrentUser\My: $CertificateThumbprint"
}
$certificate = $certificates[0]
$now = Get-Date
if ($certificate.NotBefore -gt $now -or $certificate.NotAfter -le $now) {
    throw "The signing certificate is not currently valid: $($certificate.Subject)"
}
$codeSigningOid = '1.3.6.1.5.5.7.3.3'
if (-not ($certificate.Extensions | Where-Object {
    $_ -is [System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension] -and
    @($_.EnhancedKeyUsages | Where-Object { $_.Value -eq $codeSigningOid }).Count -gt 0
})) {
    throw "The certificate does not declare the Code Signing EKU: $($certificate.Subject)"
}

if (-not $OutputPath) {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $OutputPath = Join-Path $repoRoot "artifacts\noba-archive-sparse-$stamp.msix"
}
$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)
if (Test-Path -LiteralPath $OutputPath) {
    throw "Refusing to overwrite existing package: $OutputPath"
}
$outputDirectory = Split-Path -Parent $OutputPath
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$temporaryPackagePath = Join-Path $outputDirectory ('noba-sparse-package-' + [guid]::NewGuid().ToString('N') + '.msix')

$sdkRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
$sdk = Get-ChildItem -LiteralPath $sdkRoot -Directory -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match '^10\.' } |
    Sort-Object { [version]$_.Name } -Descending |
    ForEach-Object {
        $makeAppx = Join-Path $_.FullName 'x64\makeappx.exe'
        $signTool = Join-Path $_.FullName 'x64\signtool.exe'
        if ((Test-Path -LiteralPath $makeAppx) -and (Test-Path -LiteralPath $signTool)) {
            [pscustomobject]@{ MakeAppx = $makeAppx; SignTool = $signTool }
        }
    } | Select-Object -First 1
if ($null -eq $sdk) {
    throw 'Windows SDK makeappx.exe and signtool.exe were not found.'
}

$stageRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath()).TrimEnd('\') + '\'
$stagePath = Join-Path $stageRoot ('noba-sparse-stage-' + [guid]::NewGuid().ToString('N'))
try {
    $assetSource = Join-Path $repoRoot 'packaging\sparse\Assets'
    $logos = @('Square44x44Logo.png', 'Square150x150Logo.png', 'StoreLogo.png')
    foreach ($logo in $logos) {
        if (-not (Test-Path -LiteralPath (Join-Path $assetSource $logo) -PathType Leaf)) {
            throw "Sparse package logo is missing: $logo"
        }
    }

    New-Item -ItemType Directory -Path (Join-Path $stagePath 'Assets') -Force | Out-Null
    $cli = Join-Path $PayloadPath 'noba-ar.exe'
    $manifestText = & $cli appx-manifest --publisher $certificate.Subject --package-version $PackageVersion
    if ($LASTEXITCODE -ne 0) {
        throw "Sparse manifest generation failed with exit code $LASTEXITCODE"
    }
    $manifestPath = Join-Path $stagePath 'AppxManifest.xml'
    [System.IO.File]::WriteAllText(
        $manifestPath, ($manifestText -join "`n"), [System.Text.UTF8Encoding]::new($false))
    [xml]$manifest = Get-Content -LiteralPath $manifestPath -Raw
    if ($manifest.Package.Identity.Publisher -ne $certificate.Subject) {
        throw 'Generated sparse manifest publisher does not match the exact signing certificate.'
    }
    if (-not $manifest.OuterXml.Contains('AllowExternalContent')) {
        throw 'Generated sparse manifest is missing uap10:AllowExternalContent.'
    }
    foreach ($logo in $logos) {
        Copy-Item -LiteralPath (Join-Path $assetSource $logo) `
            -Destination (Join-Path $stagePath "Assets\$logo")
    }

    # The manifest executable intentionally lives in the external payload, not inside this sparse package.
    & $sdk.MakeAppx pack /d $stagePath /p $temporaryPackagePath /nv
    if ($LASTEXITCODE -ne 0) {
        throw "MakeAppx pack failed with exit code $LASTEXITCODE"
    }
    & $sdk.SignTool sign /fd SHA256 /sha1 $certificate.Thumbprint $temporaryPackagePath
    if ($LASTEXITCODE -ne 0) {
        throw "SignTool signing failed with exit code $LASTEXITCODE"
    }
    & $sdk.SignTool verify /pa /v $temporaryPackagePath
    if ($LASTEXITCODE -ne 0) {
        throw "SignTool verification failed with exit code $LASTEXITCODE"
    }

    # Publish only after the signature passes; File.Move fails if another file appeared at the destination.
    [System.IO.File]::Move($temporaryPackagePath, $OutputPath)
    $package = Get-Item -LiteralPath $OutputPath
    Write-Output "Sparse MSIX built and signature verified: $($package.FullName) ($($package.Length) bytes)"
    Write-Output "Publisher: $($certificate.Subject); thumbprint: $($certificate.Thumbprint)"
    Write-Output 'Package-only mode: no AppX registration, installation, Explorer restart, or policy change was performed.'
} finally {
    if ($temporaryPackagePath -and (Test-Path -LiteralPath $temporaryPackagePath -PathType Leaf)) {
        [System.IO.File]::Delete($temporaryPackagePath)
    }
    $fullStagePath = [System.IO.Path]::GetFullPath($stagePath)
    if ($fullStagePath.StartsWith($stageRoot, [StringComparison]::OrdinalIgnoreCase) -and
        (Split-Path -Leaf $fullStagePath) -match '^noba-sparse-stage-[0-9a-f]{32}$' -and
        (Test-Path -LiteralPath $fullStagePath)) {
        Remove-Item -LiteralPath $fullStagePath -Recurse -Force
    }
}
