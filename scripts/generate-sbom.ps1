[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PayloadPath,
    [Parameter(Mandatory)][string]$RepositoryRoot
)

$ErrorActionPreference = 'Stop'
$PayloadPath = (Resolve-Path -LiteralPath $PayloadPath).Path
$RepositoryRoot = (Resolve-Path -LiteralPath $RepositoryRoot).Path
$assetsPath = Join-Path $RepositoryRoot 'src\NOBA.Archive.App\obj\project.assets.json'
$assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json
$packageRoots = @($assets.packageFolders.PSObject.Properties.Name)
if ($packageRoots.Count -eq 0) { throw 'The app project has no resolved NuGet package folder.' }
$packageRoot = $packageRoots[0]
$packageMap = @{}
$dependencyNames = @{}
$rootDependencyNames = @{}
foreach ($depsName in @('NOBA.Archive.App.deps.json', 'noba-ar.deps.json', 'NOBA.Archive.ShellBridge.deps.json')) {
    $depsPath = Join-Path $PayloadPath $depsName
    if (-not (Test-Path -LiteralPath $depsPath -PathType Leaf)) { throw "Missing runtime manifest $depsName" }
    $deps = Get-Content -LiteralPath $depsPath -Raw | ConvertFrom-Json
    foreach ($property in $deps.libraries.PSObject.Properties) {
        if ($property.Value.type -ne 'package') { continue }
        $parts = $property.Name.Split('/', 2)
        if ($parts.Count -ne 2) { throw "Unexpected package identity: $($property.Name)" }
        $key = $property.Name.ToLowerInvariant()
        $packageMap[$key] = [pscustomobject]@{
            Id = $parts[0]
            Version = $parts[1]
            RelativePath = [string]$property.Value.path
        }
    }
    $targetName = [string]$deps.runtimeTarget.name
    $target = $deps.targets.PSObject.Properties[$targetName].Value
    if (-not $target) { throw "Runtime dependency graph missing target $targetName in $depsName" }
    foreach ($node in $target.PSObject.Properties) {
        $parts = $node.Name.Split('/', 2)
        if ($parts.Count -ne 2) { continue }
        $nodeKey = $node.Name.ToLowerInvariant()
        if ($node.Name -match '^(NOBA\.Archive\.App|noba-ar|NOBA\.Archive\.ShellBridge)/') {
            foreach ($dependency in $node.Value.dependencies.PSObject.Properties) {
                $dependencyKey = ('{0}/{1}' -f $dependency.Name, [string]$dependency.Value).ToLowerInvariant()
                $rootDependencyNames[$dependencyKey] = $true
            }
        }
        if (-not $packageMap.ContainsKey($nodeKey)) { continue }
        foreach ($dependency in $node.Value.dependencies.PSObject.Properties) {
            $dependencyKey = ('{0}/{1}' -f $dependency.Name, [string]$dependency.Value).ToLowerInvariant()
            if ($packageMap.ContainsKey($dependencyKey)) {
                if (-not $dependencyNames.ContainsKey($nodeKey)) { $dependencyNames[$nodeKey] = @{} }
                $dependencyNames[$nodeKey][$dependencyKey] = $true
            }
        }
    }
}

$runtimeConfig = Get-Content -LiteralPath (Join-Path $PayloadPath 'NOBA.Archive.App.runtimeconfig.json') -Raw | ConvertFrom-Json
$frameworks = @($runtimeConfig.runtimeOptions.includedFrameworks | Where-Object { $_.name -eq 'Microsoft.NETCore.App' })
if ($frameworks.Count -ne 1) { throw 'Expected exactly one bundled Microsoft.NETCore.App framework.' }
$runtimeVersion = [string]$frameworks[0].version
$runtimeId = 'Microsoft.NETCore.App.Runtime.win-x64'
$runtimeKey = "$runtimeId/$runtimeVersion".ToLowerInvariant()
$packageMap[$runtimeKey] = [pscustomobject]@{
    Id = $runtimeId
    Version = $runtimeVersion
    RelativePath = "microsoft.netcore.app.runtime.win-x64/$runtimeVersion"
}

$versionOutput = @(& (Join-Path $PayloadPath 'noba-ar.exe') version 2>&1 | ForEach-Object { $_.ToString() })
if ($LASTEXITCODE -ne 0) { throw 'Could not read the product version from the built CLI.' }
if (($versionOutput -join "`n") -notmatch '(?m)^NOBA Archive (?<version>\d+\.\d+\.\d+)') {
    throw 'The CLI version output did not contain a semantic product version.'
}
$productVersion = $Matches.version
$buildStamp = ''
if (($versionOutput -join "`n") -match '(?m)^Source drop: (?<stamp>.+)$') { $buildStamp = $Matches.stamp.Trim() }

$components = [System.Collections.Generic.List[object]]::new()
$refs = @{}
foreach ($key in ($packageMap.Keys | Sort-Object)) {
    $package = $packageMap[$key]
    $sourceRoot = Join-Path $packageRoot ($package.RelativePath -replace '/', '\')
    $nuspec = Get-ChildItem -LiteralPath $sourceRoot -File -Filter '*.nuspec' | Select-Object -First 1
    if (-not $nuspec) { throw "NuGet metadata missing for $($package.Id) $($package.Version)" }
    [xml]$spec = Get-Content -LiteralPath $nuspec.FullName -Raw
    $licenseNode = $spec.package.metadata.license
    $licenseUrl = [string]$spec.package.metadata.licenseUrl
    $licenseEntry = $null
    if ($licenseNode) {
        if ([string]$licenseNode.type -eq 'file') {
            $licenseEntry = @{ license = @{ name = "See included upstream license text: $($licenseNode.InnerText)" } }
        } elseif ($licenseNode.InnerText) {
            $expression = [string]$licenseNode.InnerText
            $licenseEntry = @{ expression = $expression }
        }
    } elseif ($licenseUrl) {
        $licenseEntry = @{ license = @{ name = 'License declared by upstream package'; url = $licenseUrl } }
    }
    if (-not $licenseEntry) { throw "No machine-readable license metadata for $($package.Id) $($package.Version)" }

    $purlName = $package.Id.ToLowerInvariant()
    $purl = "pkg:nuget/$purlName@$($package.Version)"
    $refs[$key] = $purl
    $component = [ordered]@{
        type = 'library'
        'bom-ref' = $purl
        name = $package.Id
        version = $package.Version
        scope = 'required'
        purl = $purl
        licenses = @($licenseEntry)
    }
    $supplier = [string]$spec.package.metadata.authors
    if ($supplier) { $component.supplier = @{ name = $supplier } }
    $components.Add($component)
}

$nativeManifest = Get-Content -LiteralPath (Join-Path $PayloadPath 'native-manifest.json') -Raw | ConvertFrom-Json
$native = @($nativeManifest.binaries | Where-Object { $_.architecture -eq 'x64' }) | Select-Object -First 1
if (-not $native) { throw 'The x64 7-Zip record is missing from native-manifest.json.' }
$nativeRef = 'urn:noba:file:7z.dll:win-x64'
$components.Add([ordered]@{
    type = 'file'
    'bom-ref' = $nativeRef
    name = '7z.dll'
    version = [string]$native.version
    scope = 'required'
    hashes = @(@{ alg = 'SHA-256'; content = [string]$native.sha256 })
    licenses = @(@{ license = @{ name = [string]$native.license } })
    externalReferences = @(@{ type = 'distribution'; url = [string]$native.source })
})

$rootRef = "NOBA.Archive@$productVersion"
$properties = @()
if ($buildStamp) { $properties += @{ name = 'noba:buildStamp'; value = $buildStamp } }
$rootComponent = [ordered]@{
    type = 'application'
    'bom-ref' = $rootRef
    name = 'NOBA Archive'
    version = $productVersion
}
if ($properties.Count) { $rootComponent.properties = $properties }
$rootDependencies = [System.Collections.Generic.List[string]]::new()
foreach ($dependencyKey in ($rootDependencyNames.Keys | Sort-Object)) {
    $packageKey = $dependencyKey -replace '^runtimepack\.', ''
    if ($refs.ContainsKey($packageKey)) { $rootDependencies.Add($refs[$packageKey]) }
}
$rootDependencies.Add($nativeRef)
$rootDependencies = @($rootDependencies | Sort-Object -Unique)
$dependencies = [System.Collections.Generic.List[object]]::new()
$dependencies.Add(@{ ref = $rootRef; dependsOn = $rootDependencies })
foreach ($key in ($refs.Keys | Sort-Object)) {
    $dependsOn = @()
    if ($dependencyNames.ContainsKey($key)) {
        $dependsOn = @($dependencyNames[$key].Keys | ForEach-Object { $refs[$_] } | Sort-Object -Unique)
    }
    $dependencies.Add(@{ ref = $refs[$key]; dependsOn = $dependsOn })
}
$dependencies.Add(@{ ref = $nativeRef; dependsOn = @() })

$bom = [ordered]@{
    '$schema' = 'https://cyclonedx.org/schema/bom-1.6.schema.json'
    bomFormat = 'CycloneDX'
    specVersion = '1.6'
    serialNumber = 'urn:uuid:' + [guid]::NewGuid().ToString()
    version = 1
    metadata = [ordered]@{
        timestamp = [DateTimeOffset]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
        tools = @{ components = @(@{ type = 'application'; name = 'NOBA Archive SBOM generator'; version = '1.0.0' }) }
        component = $rootComponent
    }
    components = @($components.ToArray())
    dependencies = @($dependencies.ToArray())
}
$outputPath = Join-Path $PayloadPath 'bom.cdx.json'
$json = ConvertTo-Json -InputObject $bom -Depth 100
[System.IO.File]::WriteAllText($outputPath, $json, [System.Text.UTF8Encoding]::new($false))
$check = Get-Content -LiteralPath $outputPath -Raw | ConvertFrom-Json
if ($check.bomFormat -ne 'CycloneDX' -or $check.specVersion -ne '1.6' -or $check.components.Count -ne ($packageMap.Count + 1)) {
    throw 'The generated CycloneDX document did not pass its structural checks.'
}
$knownRefs = @{$rootRef = $true}
foreach ($ref in @($refs.Values) + @($nativeRef)) { $knownRefs[$ref] = $true }
$dependencyMap = @{}
foreach ($dependency in $check.dependencies) {
    if (-not $knownRefs.ContainsKey([string]$dependency.ref)) { throw "SBOM dependency references unknown component: $($dependency.ref)" }
    $dependencyMap[[string]$dependency.ref] = @($dependency.dependsOn)
    foreach ($child in @($dependency.dependsOn)) {
        if (-not $knownRefs.ContainsKey([string]$child)) { throw "SBOM edge references unknown component: $child" }
    }
}
$reachable = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
$pending = [System.Collections.Generic.Queue[string]]::new()
$pending.Enqueue($rootRef)
while ($pending.Count -gt 0) {
    $current = $pending.Dequeue()
    if (-not $reachable.Add($current)) { continue }
    foreach ($child in @($dependencyMap[$current])) { $pending.Enqueue([string]$child) }
}
if ($reachable.Count -ne $knownRefs.Count) { throw 'One or more SBOM components are not reachable from the NOBA Archive root.' }
Write-Output "CycloneDX 1.6 SBOM generated for product $productVersion with $($check.components.Count) third-party components: $outputPath"
