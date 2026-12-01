#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$BrandRoot = (Join-Path $PSScriptRoot '..\assets\brand'),
    [string]$OutputPath = (Join-Path $PSScriptRoot '..\packaging\sparse\Assets')
)

$ErrorActionPreference = 'Stop'
$BrandRoot = (Resolve-Path -LiteralPath $BrandRoot).Path
$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)
New-Item -ItemType Directory -Path $OutputPath -Force | Out-Null
Add-Type -AssemblyName System.Drawing

function Write-BrandedPng {
    param(
        [Parameter(Mandatory)][string]$Source,
        [Parameter(Mandatory)][string]$Destination,
        [Parameter(Mandatory)][int]$Size
    )

    $sourceImage = [System.Drawing.Image]::FromFile($Source)
    $bitmap = $null
    $graphics = $null
    try {
        if ($sourceImage.Width -ne $sourceImage.Height) {
            throw "Brand source must be square: $Source"
        }

        $bitmap = [System.Drawing.Bitmap]::new(
            $Size,
            $Size,
            [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $graphics.DrawImage(
            $sourceImage,
            [System.Drawing.Rectangle]::new(0, 0, $Size, $Size),
            [System.Drawing.Rectangle]::new(0, 0, $sourceImage.Width, $sourceImage.Height),
            [System.Drawing.GraphicsUnit]::Pixel)
        $bitmap.Save($Destination, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        if ($graphics) { $graphics.Dispose() }
        if ($bitmap) { $bitmap.Dispose() }
        $sourceImage.Dispose()
    }
}

$flat = Join-Path $BrandRoot '02_Flat_Icons'
$assets = @(
    @{ Source = 'NOBA_Archive_48x48.png'; Destination = 'Square44x44Logo.png'; Size = 44 },
    @{ Source = 'NOBA_Archive_180x180.png'; Destination = 'Square150x150Logo.png'; Size = 150 },
    @{ Source = 'NOBA_Archive_64x64.png'; Destination = 'StoreLogo.png'; Size = 50 }
)

foreach ($asset in $assets) {
    $source = Join-Path $flat $asset.Source
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
        throw "Required approved brand asset is missing: $source"
    }

    $destination = Join-Path $OutputPath $asset.Destination
    Write-BrandedPng -Source $source -Destination $destination -Size $asset.Size
    Write-Output ("Generated {0} from approved {1} at {2}x{2}" -f `
        $asset.Destination, $asset.Source, $asset.Size)
}
