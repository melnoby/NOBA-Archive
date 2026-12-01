#Requires -Version 5.1
<#
.SYNOPSIS
    Signs a copy of a NOBA Archive MSI and publishes it only after SignTool verifies the signature.
.DESCRIPTION
    Uses the exact code-signing certificate selected by thumbprint from CurrentUser\My. The private
    key never leaves its certificate store. The unsigned source MSI is not changed. No installer is
    run, no certificate store is modified, and no system policy is changed.
.PARAMETER InputPath
    Existing MSI to sign.
.PARAMETER CertificateThumbprint
    Exact currently valid code-signing certificate in CurrentUser\My.
.PARAMETER OutputPath
    New signed MSI path. Existing files are never overwritten.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$InputPath,
    [Parameter(Mandatory)][ValidatePattern('^[A-Fa-f0-9]{40}$')][string]$CertificateThumbprint,
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
$InputPath = (Resolve-Path -LiteralPath $InputPath).Path
if (-not (Test-Path -LiteralPath $InputPath -PathType Leaf) -or
    [System.IO.Path]::GetExtension($InputPath) -ine '.msi') {
    throw "Input must be an existing MSI file: $InputPath"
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
    $base = [System.IO.Path]::Combine(
        [System.IO.Path]::GetDirectoryName($InputPath),
        [System.IO.Path]::GetFileNameWithoutExtension($InputPath) + '-signed.msi')
    $OutputPath = $base
}
$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)
if ([string]::Equals($InputPath, $OutputPath, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Refusing to sign the input MSI in place; choose a separate output path.'
}
if (Test-Path -LiteralPath $OutputPath) {
    throw "Refusing to overwrite existing output: $OutputPath"
}
$outputDirectory = Split-Path -Parent $OutputPath
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$temporaryPath = Join-Path $outputDirectory ('noba-msi-signing-' + [guid]::NewGuid().ToString('N') + '.msi')

$sdkRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
$signTool = Get-ChildItem -LiteralPath $sdkRoot -Directory -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match '^10\.' } |
    Sort-Object { [version]$_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName 'x64\signtool.exe' } |
    Where-Object { Test-Path -LiteralPath $_ } |
    Select-Object -First 1
if (-not $signTool) {
    throw 'Windows SDK signtool.exe was not found.'
}

try {
    [System.IO.File]::Copy($InputPath, $temporaryPath)
    & $signTool sign /fd SHA256 /sha1 $certificate.Thumbprint $temporaryPath
    if ($LASTEXITCODE -ne 0) {
        throw "SignTool signing failed with exit code $LASTEXITCODE"
    }
    & $signTool verify /pa /v $temporaryPath
    if ($LASTEXITCODE -ne 0) {
        throw "SignTool verification failed with exit code $LASTEXITCODE"
    }

    # The final path appears only after signature validation; File.Move refuses an existing destination.
    [System.IO.File]::Move($temporaryPath, $OutputPath)
    $signed = Get-Item -LiteralPath $OutputPath
    Write-Output "Signed MSI verified and published: $($signed.FullName) ($($signed.Length) bytes)"
    Write-Output "Certificate: $($certificate.Subject); thumbprint: $($certificate.Thumbprint)"
    Write-Output 'The input MSI was preserved. The installer was NOT run.'
} finally {
    if (Test-Path -LiteralPath $temporaryPath -PathType Leaf) {
        [System.IO.File]::Delete($temporaryPath)
    }
}