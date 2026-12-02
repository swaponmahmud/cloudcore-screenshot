[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$assets = $PSScriptRoot
$artworkPath = Join-Path $assets 'CloudCoreScreenshot-Artwork.png'
$png = Join-Path $assets 'CloudCoreScreenshot.png'
$ico = Join-Path $assets 'CloudCoreScreenshot.ico'

function New-RoundedRectangle([Drawing.RectangleF]$Bounds, [single]$Radius) {
    $diameter = $Radius * 2
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddArc($Bounds.Left, $Bounds.Top, $diameter, $diameter, 180, 90)
    $path.AddArc($Bounds.Right - $diameter, $Bounds.Top, $diameter, $diameter, 270, 90)
    $path.AddArc($Bounds.Right - $diameter, $Bounds.Bottom - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($Bounds.Left, $Bounds.Bottom - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()
    return $path
}

$artwork = [Drawing.Image]::FromFile($artworkPath)
$tile = [Drawing.Bitmap]::new(512, 512, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
try {
    # Trim the edges of the artwork to a square while preserving the monitor's proportions.
    $side = [Math]::Min($artwork.Width, $artwork.Height)
    $sourceRect = [Drawing.Rectangle]::new(
        [int](($artwork.Width - $side) / 2), [int](($artwork.Height - $side) / 2), $side, $side)
    $tileGraphics = [Drawing.Graphics]::FromImage($tile)
    try {
        $tileGraphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $tileGraphics.DrawImage($artwork, [Drawing.Rectangle]::new(0, 0, 512, 512), $sourceRect, [Drawing.GraphicsUnit]::Pixel)
    } finally { $tileGraphics.Dispose() }

    $bitmap = [Drawing.Bitmap]::new(512, 512, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $shape = New-RoundedRectangle ([Drawing.RectangleF]::new(12, 12, 488, 488)) 100
    $brush = [Drawing.TextureBrush]::new($tile, [Drawing.Drawing2D.WrapMode]::Clamp)
    try {
        $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.Clear([Drawing.Color]::Transparent)
        $graphics.FillPath($brush, $shape)
        $bitmap.Save($png, [Drawing.Imaging.ImageFormat]::Png)
    } finally { $brush.Dispose(); $shape.Dispose(); $graphics.Dispose(); $bitmap.Dispose() }
}
finally { $tile.Dispose(); $artwork.Dispose() }

# ICO frames are PNG encoded; supported by modern Windows from Vista onward.
$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$source = [Drawing.Image]::FromFile($png)
try {
    $frames = foreach ($size in $sizes) {
        $frame = [Drawing.Bitmap]::new($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [Drawing.Graphics]::FromImage($frame)
        $stream = [IO.MemoryStream]::new()
        try {
            $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $g.DrawImage($source, 0, 0, $size, $size)
            $frame.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
            ,($stream.ToArray())
        } finally { $g.Dispose(); $frame.Dispose(); $stream.Dispose() }
    }
    $file = [IO.File]::Create($ico)
    $writer = [IO.BinaryWriter]::new($file)
    try {
        $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
        $offset = 6 + (16 * $sizes.Count)
        for ($i = 0; $i -lt $sizes.Count; $i++) {
            $dimension = [byte]($sizes[$i] % 256)
            $writer.Write([byte[]]@($dimension, $dimension, 0, 0))
            $writer.Write([uint16]1); $writer.Write([uint16]32)
            $writer.Write([int]$frames[$i].Length); $writer.Write([int]$offset)
            $offset += $frames[$i].Length
        }
        foreach ($frameBytes in $frames) { $writer.Write([byte[]]$frameBytes) }
    } finally { $writer.Dispose() }
}
finally { $source.Dispose() }

Get-Item -LiteralPath $png, $ico | Select-Object Name, Length
