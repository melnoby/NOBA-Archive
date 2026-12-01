#Requires -Version 5.1
<#
.SYNOPSIS
    Runs a disposable end-to-end archive smoke test against a built NOBA Archive payload.
.DESCRIPTION
    Uses only generated files beneath the current user's TEMP directory, checks ZIP, 7Z, TAR, and
    GZIP create/test/list/extract behavior with Arabic, nested, and empty files, compares SHA-256
    hashes, then removes its own uniquely named test directory. It never uses the user's archives.
.EXAMPLE
    .\scripts\smoke-payload.ps1 -PayloadPath .\artifacts\app-v4-...
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$PayloadPath
)

$ErrorActionPreference = 'Stop'
$PayloadPath = (Resolve-Path -LiteralPath $PayloadPath).Path
$cli = Join-Path $PayloadPath 'noba-ar.exe'
if (-not (Test-Path -LiteralPath $cli -PathType Leaf)) {
    throw "NOBA Archive CLI not found in payload: $cli"
}

$tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath()).TrimEnd('\')
$sampleRoot = Join-Path $tempRoot ('NOBA-Archive-smoke-' + [guid]::NewGuid().ToString('N'))
$sourceRoot = Join-Path $sampleRoot 'input'
$encoding = [System.Text.UTF8Encoding]::new($false)

function Invoke-Noba([string[]]$Arguments) {
    & $cli @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "noba-ar $($Arguments[0]) failed with exit code $LASTEXITCODE"
    }
}

try {
    New-Item -ItemType Directory -Path (Join-Path $sourceRoot 'nested') -Force | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $sourceRoot 'ملاحظة عربية.txt'), 'Sample text', $encoding)
    [System.IO.File]::WriteAllText((Join-Path $sourceRoot 'nested\readme.txt'), 'Nested sample', $encoding)
    [System.IO.File]::WriteAllBytes((Join-Path $sourceRoot 'empty.bin'), [byte[]]@())

    $version = & $cli version
    if ($LASTEXITCODE -ne 0) { throw "noba-ar version failed with exit code $LASTEXITCODE" }
    Write-Output $version

    foreach ($format in @('zip', '7z', 'tar')) {
        $archive = Join-Path $sampleRoot "sample.$format"
        Invoke-Noba @('create', $archive, $sourceRoot, '--format', $format, '--level', '9')
        Invoke-Noba @('test', $archive)
        Invoke-Noba @('list', $archive)

        $destination = Join-Path $sampleRoot "out-$format"
        Invoke-Noba @('extract', $archive, '-o', $destination)
        foreach ($relative in @('ملاحظة عربية.txt', 'nested\readme.txt', 'empty.bin')) {
            $original = (Get-FileHash -LiteralPath (Join-Path $sourceRoot $relative) -Algorithm SHA256).Hash
            $extracted = (Get-FileHash -LiteralPath (Join-Path $destination (Join-Path 'input' $relative)) -Algorithm SHA256).Hash
            if ($original -ne $extracted) {
                throw "SHA-256 mismatch for $format / $relative"
            }
        }
        Write-Output "PASS $format create/test/list/extract; Arabic, nested and empty-file hashes match."
    }

    $gzipArchive = Join-Path $sampleRoot 'readme.gz'
    $gzipSource = Join-Path $sourceRoot 'nested\readme.txt'
    Invoke-Noba @('create', $gzipArchive, $gzipSource, '--format', 'gzip')
    Invoke-Noba @('test', $gzipArchive)
    Invoke-Noba @('list', $gzipArchive)
    $gzipDestination = Join-Path $sampleRoot 'out-gzip'
    Invoke-Noba @('extract', $gzipArchive, '-o', $gzipDestination)
    $gzipFiles = @(Get-ChildItem -LiteralPath $gzipDestination -File)
    if ($gzipFiles.Count -ne 1) { throw "Expected one GZIP output file; found $($gzipFiles.Count)." }
    $originalGzipHash = (Get-FileHash -LiteralPath $gzipSource -Algorithm SHA256).Hash
    $extractedGzipHash = (Get-FileHash -LiteralPath $gzipFiles[0].FullName -Algorithm SHA256).Hash
    if ($originalGzipHash -ne $extractedGzipHash) { throw 'SHA-256 mismatch for GZIP.' }
    Write-Output 'PASS GZIP create/test/list/extract; extracted hash matches.'
} finally {
    $resolvedTempRoot = [System.IO.Path]::GetFullPath($tempRoot).TrimEnd('\') + '\'
    $resolvedSampleRoot = [System.IO.Path]::GetFullPath($sampleRoot)
    $leaf = Split-Path -Leaf $resolvedSampleRoot
    if ($resolvedSampleRoot.StartsWith($resolvedTempRoot, [StringComparison]::OrdinalIgnoreCase) -and
        $leaf -match '^NOBA-Archive-smoke-[0-9a-f]{32}$' -and
        (Test-Path -LiteralPath $resolvedSampleRoot -PathType Container)) {
        Remove-Item -LiteralPath $resolvedSampleRoot -Recurse -Force
    }
}
