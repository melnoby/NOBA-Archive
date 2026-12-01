#Requires -Version 5.1
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$PackageName = 'NOBA.Archive'

function Test-Elevated {
    $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [System.Security.Principal.WindowsPrincipal]::new($identity)
    return $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)
}

if (-not (Test-Elevated)) {
    throw 'Per-machine sparse-package removal must run elevated.'
}

# Deprovisioning affects future profiles only. Remove any package already registered to users too.
$provisionedPackages = @(
    Get-AppxProvisionedPackage -Online -ErrorAction Stop |
        Where-Object { $_.DisplayName -eq $PackageName }
)
foreach ($provisioned in $provisionedPackages) {
    Remove-AppxProvisionedPackage -Online -PackageName $provisioned.PackageName -ErrorAction Stop |
        Out-Null
}

$registeredPackages = @(Get-AppxPackage -AllUsers -Name $PackageName -ErrorAction Stop)
foreach ($package in $registeredPackages) {
    Remove-AppxPackage -Package $package.PackageFullName -AllUsers -ErrorAction Stop
}

Write-Output "NOBA sparse package removed for all users; deprovisioned $($provisionedPackages.Count) entry/entries."
