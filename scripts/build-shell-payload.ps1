#Requires -Version 5.1
<#
.SYNOPSIS
    DROP 08 Phase 5 - builds the B1 payload: the external location the sparse package points at.

.DESCRIPTION
    Produces the directory modern-menu-register.ps1 expects, containing at minimum:

        NOBA.Archive.App.exe              WinUI 3 application named by the sparse manifest
        NOBA.Archive.ShellAdapter.dll    native, MSVC, x64 - the IExplorerCommand server
        NOBA.Archive.ShellBridge.dll     managed, net10.0  - the real ShellMenuBuilder behind it

    WHY BOTH, AND WHY BESIDE EACH OTHER. ClrHost.cpp resolves the bridge assembly and its
    runtimeconfig relative to the ADAPTER'S OWN module directory. "Beside" is literal: a payload with
    the adapter and no bridge draws no menu at all, and the failure has nothing in any log.

    THIS SCRIPT BUILDS AND VERIFIES. IT DOES NOT DEPLOY.
      - it does not pack, sign or register anything
      - it does not create, trust or remove a certificate
      - it does not read or write a policy, Developer Mode or any registry value
      - it does not run the gate
      - it needs no elevation, and refuses none

    DETERMINISM, HONESTLY. The native project passes /Brepro so no timestamp reaches the object
    files or the PE header, and the managed build is already Deterministic with
    ContinuousIntegrationBuild set here. Two builds of the same checkout on the same machine should
    therefore produce the same bytes. Byte-for-byte equality with a DIFFERENT machine is NOT claimed:
    absolute source paths still differ, and no source-path map is configured. The script reports
    SHA256 so that is checkable rather than asserted.

    SHIPPING CONFIGURATION. The GUI and CLI are self-contained. ShellBridge remains framework-dependent
    for hostfxr compatibility, while this script places the matching Microsoft.NETCore.App runtime in
    the standard shared-framework layout inside the payload. The adapter explicitly loads app-local
    hostfxr and initializes it against that payload root, so Explorer needs no machine-wide .NET install.

.PARAMETER PayloadPath
    Where to put the payload. Defaults to artifacts\app, which is what modern-menu-register.ps1
    defaults to. Changing one without the other is the mistake this default exists to prevent.

.PARAMETER Configuration
    Release or Debug. Release by default.

.PARAMETER Clean
    Delete the payload directory first. Without this, a stale file from an earlier build survives and
    the hashes describe a directory nobody produced in one piece.

.EXAMPLE
    .\scripts\build-shell-payload.ps1

.EXAMPLE
    .\scripts\build-shell-payload.ps1 -Clean
#>
[CmdletBinding()]
param(
    [string]$PayloadPath,
    [ValidateSet('Release', 'Debug')][string]$Configuration = 'Release',
    [switch]$Clean
)

$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = (Resolve-Path (Join-Path $scriptDir '..')).Path

# The payload contract. These names are asserted against NOBA.Archive.Core's constants by
# ShellPayloadContractTests, so this list and the register script's cannot drift apart.
$AdapterDll = 'NOBA.Archive.ShellAdapter.dll'
$BridgeDll = 'NOBA.Archive.ShellBridge.dll'
$CommandLineHost = 'noba-ar.exe'
$ApplicationHost = 'NOBA.Archive.App.exe'
$NativeLibrary = '7z.dll'
$NativeLicense = 'LICENSE-7zip.txt'
$NativeManifest = 'native-manifest.json'

$AdapterProject = Join-Path $repoRoot 'src\NOBA.Archive.ShellAdapter\NOBA.Archive.ShellAdapter.vcxproj'
$BridgeProject = Join-Path $repoRoot 'src\NOBA.Archive.ShellBridge\NOBA.Archive.ShellBridge.csproj'
$CliProject = Join-Path $repoRoot 'src\NOBA.Archive.Cli\NOBA.Archive.Cli.csproj'
$AppProject = Join-Path $repoRoot 'src\NOBA.Archive.App\NOBA.Archive.App.csproj'

# The toolchain this payload was designed against (DROP08_PHASE5_VM_TOOLCHAIN.md). A difference is
# reported, never fatal: a patch bump is not a reason to refuse to build, but it IS a variable in
# anything measured afterwards, and it belongs in the transcript rather than in somebody's memory.
$VerifiedMsvc = '14.44.35207'
$VerifiedSdk = '10.0.26100.0'

function Write-Section([string]$t) { Write-Host ''; Write-Host ('=' * 78); Write-Host $t; Write-Host ('=' * 78) }
function Write-Ok  ([string]$m) { Write-Host "ok    $m" -ForegroundColor Green }
function Write-Bad ([string]$m) { Write-Host "FAIL  $m" -ForegroundColor Red }
function Write-Note([string]$m) { Write-Host "warn  $m" -ForegroundColor Yellow }

function Import-MsvcEnvironment {
    # vswhere, not PATH. A plain PowerShell prompt is not a developer prompt, and cl.exe will not be
    # there. The -requires string is the same component id the toolchain verification asked for.
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (-not (Test-Path $vswhere)) {
        Write-Bad 'vswhere.exe not found. Visual Studio Build Tools with the C++ workload are required.'
        return $false
    }

    $vsPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if ($vsPath) { $vsPath = @($vsPath)[0] }
    if (-not $vsPath) {
        Write-Bad 'no install satisfies -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64'
        return $false
    }

    $vcvars = Join-Path $vsPath 'VC\Auxiliary\Build\vcvars64.bat'
    if (-not (Test-Path $vcvars)) {
        Write-Bad "vcvars64.bat not found at $vcvars"
        return $false
    }

    $dump = & cmd.exe /c "`"$vcvars`" >nul 2>&1 && set"
    if ($LASTEXITCODE -ne 0) {
        Write-Bad "vcvars64.bat failed (exit $LASTEXITCODE)"
        return $false
    }
    foreach ($line in $dump) {
        $i = $line.IndexOf('=')
        if ($i -gt 0) { Set-Item -Path ("Env:" + $line.Substring(0, $i)) -Value $line.Substring($i + 1) -ErrorAction SilentlyContinue }
    }

    if (-not (Get-Command msbuild.exe -ErrorAction SilentlyContinue)) {
        Write-Bad 'msbuild.exe is not on PATH after importing vcvars64.bat.'
        return $false
    }
    return $true
}

# =================================================================================================
Write-Section 'DROP 08 Phase 5 - B1 payload build'
# =================================================================================================
Write-Host "repo          : $repoRoot"
Write-Host "configuration : $Configuration"
Write-Host ''
Write-Host 'This script builds and verifies. It registers nothing, signs nothing, creates no'
Write-Host 'certificate, writes no registry value, and does not run the gate.'

if (-not $PayloadPath) { $PayloadPath = Join-Path $repoRoot 'artifacts\app' }
Write-Host "payload       : $PayloadPath"

# =================================================================================================
Write-Section '1. TOOLCHAIN'
# =================================================================================================
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) { Write-Bad 'dotnet is not on PATH.'; exit 1 }
$sdkVersion = (& dotnet --version | Select-Object -First 1)
Write-Ok ".NET SDK $sdkVersion"

if (-not (Import-MsvcEnvironment)) { exit 1 }

$toolset = $env:VCToolsVersion
$winsdk = if ($env:WindowsSDKVersion) { $env:WindowsSDKVersion.TrimEnd('\') } else { '(unset)' }
Write-Ok "MSVC toolset $toolset"
Write-Ok "Windows SDK  $winsdk"

if ($toolset -ne $VerifiedMsvc) { Write-Note "MSVC differs from the verified toolchain ($VerifiedMsvc). Recorded, not fatal." }
if ($winsdk -ne $VerifiedSdk) { Write-Note "Windows SDK differs from the verified toolchain ($VerifiedSdk). Recorded, not fatal." }

# =================================================================================================
Write-Section '2. PAYLOAD DIRECTORY'
# =================================================================================================
if ($Clean -and (Test-Path $PayloadPath)) {
    Remove-Item $PayloadPath -Recurse -Force
    Write-Ok 'cleaned'
} elseif (Test-Path $PayloadPath) {
    Write-Note 'the payload directory already exists; a stale file from an earlier build will survive.'
    Write-Host '      Use -Clean when the hashes need to describe a directory produced in one piece.'
}
New-Item -ItemType Directory -Path $PayloadPath -Force | Out-Null
Write-Ok $PayloadPath

# =================================================================================================
Write-Section '3. MANAGED - ShellBridge'
# =================================================================================================
# Publish with shipping NuGet package references. The adapter needs the bridge closure beside it,
# including referenced assemblies, deps.json and runtimeconfig.json for hostfxr.
& dotnet publish $BridgeProject -c $Configuration -r win-x64 --self-contained false -o $PayloadPath `
    -p:ContinuousIntegrationBuild=true --nologo
if ($LASTEXITCODE -ne 0) { Write-Bad "publishing the bridge failed ($LASTEXITCODE)"; exit 1 }
Write-Ok "published to $PayloadPath"

# =================================================================================================
Write-Section '4. MANAGED - command-line host'
# =================================================================================================
# The CLI is self-contained, since the product must not depend on a machine-wide .NET install.
# NobaSubCommand resolves it beside the adapter, so the shell payload must include noba-ar.exe.
& dotnet publish $CliProject -c $Configuration -r win-x64 --self-contained true -o $PayloadPath `
    -p:ContinuousIntegrationBuild=true --nologo
if ($LASTEXITCODE -ne 0) { Write-Bad "publishing the command-line host failed ($LASTEXITCODE)"; exit 1 }
Write-Ok 'published'

# =================================================================================================
Write-Section '4b. WINUI - application host'
# =================================================================================================
# The GUI and CLI publish self-contained .NET runtimes, so core use needs no machine-wide .NET install.
# Windows App SDK files are included by WindowsAppSDKSelfContained in the App project.
& dotnet publish $AppProject -c $Configuration -r win-x64 --self-contained true -p:Platform=x64 -o $PayloadPath --nologo
if ($LASTEXITCODE -ne 0) { Write-Bad "publishing the application failed ($LASTEXITCODE)"; exit 1 }
if (-not (Test-Path (Join-Path $PayloadPath $ApplicationHost))) {
    Write-Bad "publishing completed but $ApplicationHost is missing"
    exit 1
}
Write-Ok "$ApplicationHost published to $PayloadPath"
# Assert the two launchable product executables carry .NET rather than relying on a machine install.
foreach ($runtimeConfigName in @('NOBA.Archive.App.runtimeconfig.json', 'noba-ar.runtimeconfig.json')) {
    $runtimeConfigPath = Join-Path $PayloadPath $runtimeConfigName
    if (-not (Test-Path -LiteralPath $runtimeConfigPath -PathType Leaf)) {
        Write-Bad "self-contained runtime configuration is missing: $runtimeConfigName"
        exit 1
    }
    $runtimeConfig = Get-Content -LiteralPath $runtimeConfigPath -Raw | ConvertFrom-Json
    $bundledFramework = @($runtimeConfig.runtimeOptions.includedFrameworks | Where-Object { $_.name -eq 'Microsoft.NETCore.App' })
    if ($bundledFramework.Count -eq 0) {
        Write-Bad "$runtimeConfigName still requires a machine-wide Microsoft.NETCore.App runtime"
        exit 1
    }
}
Write-Ok 'GUI and CLI runtimeconfigs include Microsoft.NETCore.App'

# A managed library hosted through hostfxr cannot use a self-contained runtimeconfig. Ship the
# matching runtime pack in the portable dotnet layout instead of depending on Program Files\dotnet.
$runtimeVersion = [string]$bundledFramework[0].version
$globalPackagesPath = (& dotnet nuget locals global-packages --list | Select-Object -First 1) -replace '^global-packages:\s*', ''
if (-not $globalPackagesPath) {
    Write-Bad 'could not resolve the NuGet global package cache for the .NET runtime pack'
    exit 1
}
$runtimePackPath = Join-Path $globalPackagesPath "microsoft.netcore.app.runtime.win-x64\$runtimeVersion\runtimes\win-x64"
$frameworkSource = Join-Path $runtimePackPath 'lib\net10.0'
$nativeSource = Join-Path $runtimePackPath 'native'
if (-not (Test-Path -LiteralPath $frameworkSource -PathType Container) -or
    -not (Test-Path -LiteralPath $nativeSource -PathType Container)) {
    Write-Bad "the Microsoft.NETCore.App $runtimeVersion win-x64 runtime pack is incomplete: $runtimePackPath"
    exit 1
}
$sharedRuntime = Join-Path $PayloadPath "shared\Microsoft.NETCore.App\$runtimeVersion"
New-Item -ItemType Directory -Path $sharedRuntime -Force | Out-Null
Copy-Item -Path (Join-Path $frameworkSource '*') -Destination $sharedRuntime -Recurse -Force
Copy-Item -Path (Join-Path $nativeSource '*') -Destination $sharedRuntime -Recurse -Force
if (-not (Test-Path -LiteralPath (Join-Path $sharedRuntime 'System.Private.CoreLib.dll') -PathType Leaf) -or
    -not (Test-Path -LiteralPath (Join-Path $sharedRuntime 'hostpolicy.dll') -PathType Leaf)) {
    Write-Bad 'the bundled shared framework is missing required managed or native runtime files'
    exit 1
}
Write-Ok "Microsoft.NETCore.App $runtimeVersion bundled at shared\Microsoft.NETCore.App\$runtimeVersion"

# 7-Zip is shipped as a replaceable LGPL library. The matching license notice and the source/hash
# manifest must travel with every payload that contains the DLL.
foreach ($asset in @(
    @{ Source = (Join-Path $repoRoot 'native\LICENSE-7zip.txt'); Name = $NativeLicense },
    @{ Source = (Join-Path $repoRoot 'installer\native-manifest.json'); Name = $NativeManifest }
)) {
    if (-not (Test-Path -LiteralPath $asset.Source)) {
        Write-Bad "required native dependency notice is missing: $($asset.Source)"
        exit 1
    }
    Copy-Item -LiteralPath $asset.Source -Destination (Join-Path $PayloadPath $asset.Name) -Force
}
Write-Ok '7-Zip license notice and native binary manifest copied into the payload'

# Include the exact legal metadata/notices for every managed package and the bundled .NET runtime.
$noticeScript = Join-Path $repoRoot 'scripts\copy-third-party-notices.ps1'
if (-not (Test-Path -LiteralPath $noticeScript -PathType Leaf)) {
    Write-Bad "third-party notice builder is missing: $noticeScript"
    exit 1
}
try {
    & $noticeScript -PayloadPath $PayloadPath -RepositoryRoot $repoRoot
} catch {
    Write-Bad "building third-party notices failed: $($_.Exception.Message)"
    exit 1
}
if (-not (Test-Path -LiteralPath (Join-Path $PayloadPath 'ThirdPartyNotices.md') -PathType Leaf)) {
    Write-Bad 'ThirdPartyNotices.md was not generated'
    exit 1
}
Write-Ok 'managed-package and .NET runtime notices copied into the payload'

# Generate a per-build CycloneDX SBOM from the same resolved dependency manifests.
$sbomScript = Join-Path $repoRoot 'scripts\generate-sbom.ps1'
if (-not (Test-Path -LiteralPath $sbomScript -PathType Leaf)) {
    Write-Bad "SBOM generator is missing: $sbomScript"
    exit 1
}
try {
    & $sbomScript -PayloadPath $PayloadPath -RepositoryRoot $repoRoot
} catch {
    Write-Bad "SBOM generation failed: $($_.Exception.Message)"
    exit 1
}
if (-not (Test-Path -LiteralPath (Join-Path $PayloadPath 'bom.cdx.json') -PathType Leaf)) {
    Write-Bad 'bom.cdx.json was not generated'
    exit 1
}
Write-Ok 'CycloneDX 1.6 SBOM generated and parsed'

# The sparse manifest resolves its visual resources from the external location at runtime. Keep the
# three files in both the external payload and the identity package's manifest directory.
$packageAssets = Join-Path $repoRoot 'packaging\sparse\Assets'
$payloadAssets = Join-Path $PayloadPath 'Assets'
New-Item -ItemType Directory -Path $payloadAssets -Force | Out-Null
foreach ($logo in @('Square44x44Logo.png', 'Square150x150Logo.png', 'StoreLogo.png')) {
    $sourceLogo = Join-Path $packageAssets $logo
    if (-not (Test-Path -LiteralPath $sourceLogo -PathType Leaf)) {
        Write-Bad "required sparse-package asset is missing: $sourceLogo"
        exit 1
    }
    Copy-Item -LiteralPath $sourceLogo -Destination (Join-Path $payloadAssets $logo) -Force
}
Write-Ok 'sparse-package logo assets copied into the external payload'

$nativeManifestPath = Join-Path $PayloadPath $NativeManifest
$nativeManifestDocument = Get-Content -LiteralPath $nativeManifestPath -Raw | ConvertFrom-Json
$nativeRecord = @($nativeManifestDocument.binaries | Where-Object { $_.architecture -eq 'x64' }) | Select-Object -First 1
$nativeDllPath = Join-Path $PayloadPath $NativeLibrary
if ($null -eq $nativeRecord -or -not (Test-Path -LiteralPath $nativeDllPath)) {
    Write-Bad 'the x64 native library or its manifest entry is missing from the payload'
    exit 1
}
$nativeDllVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($nativeDllPath).ProductVersion
$nativeDllHash = (Get-FileHash -LiteralPath $nativeDllPath -Algorithm SHA256).Hash
if ($nativeDllVersion -ne $nativeRecord.version -or
    $nativeDllHash -ne $nativeRecord.sha256) {
    Write-Bad ("7z.dll does not match the x64 native manifest (version {0}, SHA-256 {1})" -f `
        $nativeDllVersion, $nativeDllHash)
    exit 1
}
Write-Ok "7z.dll matches the native manifest (version $nativeDllVersion, SHA-256 $nativeDllHash)"

# =================================================================================================
Write-Section '5. NATIVE - ShellAdapter'
# =================================================================================================
& msbuild.exe $AdapterProject /p:Configuration=$Configuration /p:Platform=x64 /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { Write-Bad "building the adapter failed ($LASTEXITCODE)"; exit 1 }

$adapterBuilt = Join-Path (Split-Path -Parent $AdapterProject) "x64\$Configuration\$AdapterDll"
if (-not (Test-Path $adapterBuilt)) {
    Write-Bad "msbuild reported success but $AdapterDll is not at $adapterBuilt"
    exit 1
}
Copy-Item $adapterBuilt (Join-Path $PayloadPath $AdapterDll) -Force
Write-Ok "built and copied: $AdapterDll"

Write-Section '5b. NATIVE ARGUMENT ROUND-TRIP TESTS'
$testSource = Join-Path $repoRoot 'tests\NOBA.Archive.ShellAdapter.Tests\command_line_tests.cpp'
$testDir = Join-Path $env:TEMP ("noba-shell-adapter-tests-" + [guid]::NewGuid().ToString('N'))
$testExe = Join-Path $testDir 'command_line_tests.exe'
New-Item -ItemType Directory -Path $testDir -Force | Out-Null
try {
    $testArgs = @(
        '/nologo', '/std:c++17', '/W4', '/WX', '/EHsc', '/permissive-',
        "/I$(Split-Path -Parent $AdapterProject)",
        "/Fo$testDir\",
        "/Fe$testExe",
        $testSource,
        'shell32.lib'
    )
    & cl.exe @testArgs
    if ($LASTEXITCODE -ne 0) { Write-Bad "argument test compilation failed ($LASTEXITCODE)"; exit 1 }
    & $testExe
    if ($LASTEXITCODE -ne 0) { Write-Bad "argument round-trip tests failed ($LASTEXITCODE)"; exit 1 }
    Write-Ok 'Windows CommandLineToArgvW round-trip checks passed'

    $hostfxrSource = Join-Path $repoRoot 'tests\NOBA.Archive.ShellAdapter.Tests\hostfxr_smoke.cpp'
    $hostfxrTestExe = Join-Path $testDir 'hostfxr_smoke.exe'
    $hostfxrArgs = @(
        '/nologo', '/std:c++17', '/W4', '/WX', '/EHsc', '/permissive-',
        "/Fo$testDir\",
        "/Fe$hostfxrTestExe",
        $hostfxrSource
    )
    & cl.exe @hostfxrArgs
    if ($LASTEXITCODE -ne 0) { Write-Bad "app-local hostfxr smoke compilation failed ($LASTEXITCODE)"; exit 1 }
    & $hostfxrTestExe ([System.IO.Path]::GetFullPath($PayloadPath))
    if ($LASTEXITCODE -ne 0) { Write-Bad "app-local hostfxr smoke failed ($LASTEXITCODE)"; exit 1 }
    Write-Ok 'bundled ShellBridge runtime loaded and queried through app-local hostfxr'
} finally {
    $resolvedTempRoot = [System.IO.Path]::GetFullPath($env:TEMP).TrimEnd('\') + '\'
    $resolvedTestDir = [System.IO.Path]::GetFullPath($testDir)
    if ($resolvedTestDir.StartsWith($resolvedTempRoot, [StringComparison]::OrdinalIgnoreCase) -and
        (Test-Path -LiteralPath $resolvedTestDir)) {
        Remove-Item -LiteralPath $resolvedTestDir -Recurse -Force
    }
}

# =================================================================================================
Write-Section '6. VERIFY THE PAYLOAD'
# =================================================================================================
# These files are required by the sparse manifest and shell activation contract. Other payload
# contents are reported; these entry points are asserted.
$required = @($AdapterDll, $BridgeDll, $ApplicationHost, $NativeLibrary, $NativeLicense, $NativeManifest, 'ThirdPartyNotices.md', 'bom.cdx.json')
$missing = @()
foreach ($f in $required) {
    if (-not (Test-Path (Join-Path $PayloadPath $f))) { $missing += $f }
}
if ($missing.Count -gt 0) {
    Write-Bad ("the payload is missing: " + ($missing -join ', '))
    Write-Host '      modern-menu-register.ps1 refuses a payload without these, and it is right to:'
    Write-Host '      the package registers a COM class whose Path points at the adapter, and the'
    Write-Host '      adapter loads the bridge from its own directory. Either one absent is a menu'
    Write-Host '      entry that activates nothing.'
    exit 1
}
Write-Ok "required application and shell payload files present"

# The runtimeconfig is what hostfxr is actually handed. Its absence is the same failure as a missing
# bridge, arriving one step later.
$runtimeConfig = Join-Path $PayloadPath 'NOBA.Archive.ShellBridge.runtimeconfig.json'
if (-not (Test-Path $runtimeConfig)) {
    Write-Bad 'NOBA.Archive.ShellBridge.runtimeconfig.json is missing - hostfxr is initialised with it by name.'
    exit 1
}
$bridgeRuntime = Get-Content -LiteralPath $runtimeConfig -Raw | ConvertFrom-Json
$bridgeFramework = $bridgeRuntime.runtimeOptions.framework
if ($null -eq $bridgeFramework -or $bridgeFramework.name -ne 'Microsoft.NETCore.App') {
    Write-Bad 'ShellBridge runtimeconfig must request Microsoft.NETCore.App from the app-local shared runtime.'
    exit 1
}
if (-not (Test-Path -LiteralPath (Join-Path $PayloadPath 'hostfxr.dll') -PathType Leaf)) {
    Write-Bad 'app-local hostfxr.dll is missing from the payload.'
    exit 1
}
$sharedFrameworkRoot = Join-Path $PayloadPath 'shared\Microsoft.NETCore.App'
$localFrameworks = @(Get-ChildItem -LiteralPath $sharedFrameworkRoot -Directory | Where-Object { $_.Name -match '^10\.0\.' })
if ($localFrameworks.Count -eq 0) {
    Write-Bad 'no .NET 10 shared framework is bundled beside the ShellBridge runtimeconfig.'
    exit 1
}
$selectedFramework = $localFrameworks | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
Write-Ok "app-local hostfxr and Microsoft.NETCore.App $($selectedFramework.Name) present"

if (Test-Path (Join-Path $PayloadPath $CommandLineHost)) {
    Write-Ok "$CommandLineHost present - the headless verbs can start"
} else {
    Write-Note "$CommandLineHost is NOT in the payload. The menu will draw and its entries will start nothing."
}

# =================================================================================================
Write-Section '7. HASHES'
# =================================================================================================
Write-Host 'SHA256 of the contract files. Compare across builds to see whether the payload changed;'
Write-Host 'they are not claimed to match a build on a different machine (see -DESCRIPTION).'
Write-Host ''
foreach ($f in ($required + @($CommandLineHost))) {
    $path = Join-Path $PayloadPath $f
    if (Test-Path $path) {
        $hash = (Get-FileHash -Path $path -Algorithm SHA256).Hash
        Write-Host ("  {0}  {1}" -f $hash, $f)
    } else {
        Write-Host ("  {0}  {1}" -f ('-' * 64), $f)
    }
}

$fileCount = @(Get-ChildItem -Path $PayloadPath -File -Recurse).Count
Write-Host ''
Write-Host ("payload: {0} file(s) in {1}" -f $fileCount, $PayloadPath)

# =================================================================================================
Write-Section 'NEXT'
# =================================================================================================
Write-Host '  Nothing has been registered, signed or trusted. The next step reads two registry values'
Write-Host '  and creates nothing:'
Write-Host ''
Write-Host '    .\scripts\modern-menu-register.ps1 -PreconditionsOnly'
Write-Host ''
Write-Host '  Exit 0 means the package can be registered on this machine; exit 2 means BLOCKED BY'
Write-Host '  ENVIRONMENT, which is not a product failure and not a signing problem.'
exit 0
