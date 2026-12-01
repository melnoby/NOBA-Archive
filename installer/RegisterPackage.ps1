#Requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$PackagePath,
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$ExternalLocation
)

$ErrorActionPreference = 'Stop'
$PackageName = 'NOBA.Archive'
$PolicyKey = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Appx'
$UnlockKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock'

function Test-Elevated {
    $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [System.Security.Principal.WindowsPrincipal]::new($identity)
    return $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Read-Dword([string]$Key, [string]$Name) {
    try {
        $value = Get-ItemProperty -LiteralPath $Key -Name $Name -ErrorAction Stop
        return [int]$value.$Name
    } catch {
        return $null
    }
}

if (-not (Test-Elevated)) {
    throw 'Per-machine sparse-package registration must run elevated.'
}
if (-not (Test-Path -LiteralPath $PackagePath -PathType Leaf)) {
    throw "Sparse package not found: $PackagePath"
}
if (-not (Test-Path -LiteralPath $ExternalLocation -PathType Container)) {
    throw "External content directory not found: $ExternalLocation"
}

$policyTrusted = Read-Dword -Key $PolicyKey -Name 'AllowAllTrustedApps'
$unlockTrusted = Read-Dword -Key $UnlockKey -Name 'AllowAllTrustedApps'
$unlockDeveloper = Read-Dword -Key $UnlockKey -Name 'AllowDevelopmentWithoutDevLicense'

# Group Policy wins over the user setting. Never change either key from an installer.
$permitted = if ($null -ne $policyTrusted) {
    $policyTrusted -eq 1
} else {
    $unlockTrusted -eq 1 -or $unlockDeveloper -eq 1
}

if (-not $permitted) {
    Write-Output 'NOBA modern Explorer menu not registered: sideloading is blocked or not enabled.'
    Write-Output "Policy: $PolicyKey\AllowAllTrustedApps = $(if ($null -eq $policyTrusted) { '(unset)' } else { $policyTrusted })"
    Write-Output "Setting: $UnlockKey\AllowAllTrustedApps = $(if ($null -eq $unlockTrusted) { '(unset)' } else { $unlockTrusted })"
    Write-Output "Developer Mode: $UnlockKey\AllowDevelopmentWithoutDevLicense = $(if ($null -eq $unlockDeveloper) { '(unset)' } else { $unlockDeveloper })"
    exit 2
}

$runtimeConfigPath = Join-Path $ExternalLocation 'NOBA.Archive.ShellBridge.runtimeconfig.json'
$hostfxrPath = Join-Path $ExternalLocation 'hostfxr.dll'
if (-not (Test-Path -LiteralPath $runtimeConfigPath -PathType Leaf) -or
    -not (Test-Path -LiteralPath $hostfxrPath -PathType Leaf)) {
    Write-Output 'NOBA modern Explorer menu not registered: the external payload is missing its app-local ShellBridge runtime.'
    exit 3
}
$runtimeConfig = Get-Content -LiteralPath $runtimeConfigPath -Raw | ConvertFrom-Json
$framework = $runtimeConfig.runtimeOptions.framework
$sharedFrameworkRoot = Join-Path $ExternalLocation 'shared\Microsoft.NETCore.App'
$sharedFrameworks = @(Get-ChildItem -LiteralPath $sharedFrameworkRoot -Directory -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match '^10\.0\.' } | Sort-Object { [version]$_.Name })
if ($null -eq $framework -or $framework.name -ne 'Microsoft.NETCore.App' -or $sharedFrameworks.Count -eq 0) {
    Write-Output 'NOBA modern Explorer menu not registered: the external payload is missing its bundled .NET 10 shared runtime.'
    exit 3
}
# Per-machine sparse package lifecycle. Do not replace this with plain Add-AppxPackage:
# that would register only for the elevated installer principal.
Add-AppxPackage -Path $PackagePath -Stage -ExternalLocation $ExternalLocation -ErrorAction Stop
Add-AppxProvisionedPackage -Online -PackagePath $PackagePath -ErrorAction Stop | Out-Null
Write-Output "NOBA sparse package staged and provisioned: $PackageName"
