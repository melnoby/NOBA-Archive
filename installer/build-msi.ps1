#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$PayloadPath = (Join-Path $PSScriptRoot '..\artifacts\app'),
    [string]$OutputPath,
    [ValidatePattern('^\d+\.\d+\.\d+$')][string]$ProductVersion = '0.1.0'
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$PayloadPath = (Resolve-Path $PayloadPath).Path
$requiredFiles = @(
    'NOBA.Archive.App.exe',
    'NOBA.Archive.App.runtimeconfig.json',
    'noba-ar.exe',
    'noba-ar.runtimeconfig.json',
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
foreach ($name in $requiredFiles) {
    $path = Join-Path $PayloadPath $name
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Payload is incomplete; required file missing: $name"
    }
}

$bridgeRuntimeConfig = Get-Content -LiteralPath (Join-Path $PayloadPath 'NOBA.Archive.ShellBridge.runtimeconfig.json') -Raw | ConvertFrom-Json
if ($null -eq $bridgeRuntimeConfig.runtimeOptions.framework -or
    $bridgeRuntimeConfig.runtimeOptions.framework.name -ne 'Microsoft.NETCore.App') {
    throw 'ShellBridge must use a framework-dependent runtimeconfig hosted from the payload-local shared runtime.'
}
$sharedFrameworkRoot = Join-Path $PayloadPath 'shared\Microsoft.NETCore.App'
$sharedFrameworks = @(Get-ChildItem -LiteralPath $sharedFrameworkRoot -Directory -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match '^10\.0\.' })
if ($sharedFrameworks.Count -eq 0) {
    throw 'The payload has no bundled .NET 10 runtime at shared\Microsoft.NETCore.App.'
}

foreach ($name in @('NOBA.Archive.App.runtimeconfig.json', 'noba-ar.runtimeconfig.json')) {
    $config = Get-Content -LiteralPath (Join-Path $PayloadPath $name) -Raw | ConvertFrom-Json
    $included = @($config.runtimeOptions.includedFrameworks | Where-Object { $_.name -eq 'Microsoft.NETCore.App' })
    if ($included.Count -eq 0) {
        throw "$name is framework-dependent; build the self-contained product payload first."
    }
}

$wix = Get-Command wix.exe -ErrorAction SilentlyContinue
if (-not $wix) { $wix = Get-Command wix -ErrorAction SilentlyContinue }
if (-not $wix) { throw 'WiX Toolset CLI was not found. Install a pinned WiX 5 release and retry.' }

if (-not $OutputPath) {
    $OutputPath = Join-Path $repoRoot "artifacts\noba-archive-$ProductVersion-x64-unsigned.msi"
}
$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)
$outputDirectory = Split-Path -Parent $OutputPath
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$sourcePath = [System.IO.Path]::ChangeExtension($OutputPath, '.wxs')
if (Test-Path -LiteralPath $OutputPath) { throw "Refusing to overwrite MSI: $OutputPath" }
if (Test-Path -LiteralPath $sourcePath) { throw "Refusing to overwrite WiX authoring: $sourcePath" }

$xml = New-Object System.Text.StringBuilder
[void]$xml.AppendLine('<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">')
[void]$xml.AppendLine(('  <Package Name="NOBA Archive" Manufacturer="NOBA" Version="{0}" UpgradeCode="8FA4C5B1-FB8E-4B83-95C2-0739C0917B5A" Scope="perMachine" InstallerVersion="500">' -f $ProductVersion))
[void]$xml.AppendLine('    <MajorUpgrade DowngradeErrorMessage="A newer version of NOBA Archive is already installed." />')
[void]$xml.AppendLine('    <MediaTemplate CompressionLevel="high" EmbedCab="yes" />')
[void]$xml.AppendLine('    <StandardDirectory Id="ProgramFiles64Folder">')
[void]$xml.AppendLine('      <Directory Id="INSTALLFOLDER" Name="NOBA Archive">')

$componentIds = New-Object 'System.Collections.Generic.List[string]'
$fileCounter = 0
$hashProvider = [System.Security.Cryptography.SHA256]::Create()
function Escape-Xml([string]$value) {
    return [System.Security.SecurityElement]::Escape($value)
}
function Get-DirectoryId([string]$relativePath) {
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($relativePath.ToLowerInvariant().Replace('/', '\'))
    try { $hash = $hashProvider.ComputeHash($bytes) } finally { }
    $suffix = ([System.BitConverter]::ToString($hash) -replace '-', '').Substring(0, 16)
    return "dir$suffix"
}
function Add-PayloadDirectory([string]$relativePath, [int]$depth) {
    $fullPath = if ($relativePath) { Join-Path $PayloadPath $relativePath } else { $PayloadPath }
    $indent = ' ' * $depth
    $files = @(Get-ChildItem -LiteralPath $fullPath -File | Sort-Object Name)
    foreach ($file in $files) {
        $script:fileCounter++
        $componentId = 'cmp{0:D5}' -f $script:fileCounter
        $fileId = 'file{0:D5}' -f $script:fileCounter
        $script:componentIds.Add($componentId)
        $source = Escape-Xml $file.FullName
        [void]$xml.AppendLine("$indent<Component Id=`"$componentId`" Guid=`"*`">")
        if ($file.Name -ieq 'NOBA.Archive.App.exe') {
            [void]$xml.AppendLine("$indent  <File Id=`"$fileId`" Source=`"$source`" KeyPath=`"yes`">")
            [void]$xml.AppendLine(' '.PadRight($depth + 2) + '<Shortcut Id="StartMenuNOBAArchive" Directory="ProgramMenuFolder" Name="NOBA Archive" WorkingDirectory="INSTALLFOLDER" Advertise="yes" />')
            [void]$xml.AppendLine("$indent  </File>")
        } else {
            [void]$xml.AppendLine("$indent  <File Id=`"$fileId`" Source=`"$source`" KeyPath=`"yes`" />")
        }
        [void]$xml.AppendLine("$indent</Component>")
    }

    $directories = @(Get-ChildItem -LiteralPath $fullPath -Directory | Sort-Object Name)
    foreach ($directory in $directories) {
        $childRelative = if ($relativePath) { Join-Path $relativePath $directory.Name } else { $directory.Name }
        $directoryId = Get-DirectoryId $childRelative
        $directoryName = Escape-Xml $directory.Name
        [void]$xml.AppendLine("$indent<Directory Id=`"$directoryId`" Name=`"$directoryName`">")
        Add-PayloadDirectory $childRelative ($depth + 2)
        [void]$xml.AppendLine("$indent</Directory>")
    }
}

Add-PayloadDirectory '' 10
$registryComponent = 'InstallPathRegistry'
$componentIds.Add($registryComponent)
[void]$xml.AppendLine('        <Component Id="InstallPathRegistry" Guid="*">')
[void]$xml.AppendLine('          <RegistryValue Root="HKLM" Key="SOFTWARE\NOBA\Archive" Name="InstallPath" Value="[INSTALLFOLDER]" Type="string" KeyPath="yes" />')
[void]$xml.AppendLine('        </Component>')
[void]$xml.AppendLine('      </Directory>')
[void]$xml.AppendLine('    </StandardDirectory>')
[void]$xml.AppendLine('    <StandardDirectory Id="ProgramMenuFolder" />')
[void]$xml.AppendLine('    <Feature Id="Main" Title="NOBA Archive" Level="1">')
foreach ($componentId in $componentIds) {
    [void]$xml.AppendLine("      <ComponentRef Id=`"$componentId`" />")
}
[void]$xml.AppendLine('    </Feature>')
[void]$xml.AppendLine('  </Package>')
[void]$xml.AppendLine('</Wix>')
$hashProvider.Dispose()
[System.IO.File]::WriteAllText($sourcePath, $xml.ToString(), [System.Text.UTF8Encoding]::new($false))

& $wix.Source build $sourcePath -arch x64 -o $OutputPath
if ($LASTEXITCODE -ne 0) { throw "WiX build failed with exit code $LASTEXITCODE" }

# WiX correctly reads PE resource languages into the MSI File table, but WinUI's
# Microsoft.ui.xaml.dll and its MUI satellites contain LANGIDs that MSI ICE03 rejects
# (including undefined/custom Windows locale IDs). Preserve every binary and its
# resources; make only the MSI file-versioning language field neutral for those files.
$installer = New-Object -ComObject WindowsInstaller.Installer
$database = $installer.OpenDatabase($OutputPath, 1) # msiOpenDatabaseModeTransact
$fileView = $database.OpenView('SELECT `File`,`FileName` FROM `File`')
$fileView.Execute()
$neutralLanguageFileIds = New-Object 'System.Collections.Generic.List[string]'
while ($record = $fileView.Fetch()) {
    $fileKey = $record.StringData(1)
    $fileName = ($record.StringData(2) -split '\|')[-1]
    if ($fileName.EndsWith('.mui', [StringComparison]::OrdinalIgnoreCase) -or
        $fileName -ieq 'Microsoft.ui.xaml.dll' -or
        $fileName -ieq 'Microsoft.UI.Xaml.Phone.dll') {
        $neutralLanguageFileIds.Add($fileKey)
    }
}
$fileView.Close()
foreach ($fileKey in $neutralLanguageFileIds) {
    if ($fileKey -notmatch '^file\d{5}$') { throw "Unexpected MSI File key: $fileKey" }
    $languageView = $database.OpenView("UPDATE `File` SET `Language` = '0' WHERE `File` = '$fileKey'")
    $languageView.Execute()
    $languageView.Close()
}
$database.Commit()
Write-Output "Neutral MSI language metadata applied to $($neutralLanguageFileIds.Count) WinUI/MUI files; payload files remain unchanged."

& $wix.Source msi validate $OutputPath
if ($LASTEXITCODE -ne 0) { throw "WiX MSI validation failed with exit code $LASTEXITCODE" }
Write-Output 'WiX ICE validation passed.'

$msi = Get-Item -LiteralPath $OutputPath
Write-Output "Unsigned x64 MSI built: $($msi.FullName) ($($msi.Length) bytes)"
Write-Output "WiX authoring: $sourcePath"
Write-Output 'This MSI installs the self-contained GUI/CLI and the bundled .NET shared runtime for ShellBridge. Modern Explorer registration remains a separate signed sparse-MSIX step.'
