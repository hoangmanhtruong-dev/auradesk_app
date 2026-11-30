# Tạo bộ icon cho AuraDesk (PNG + ICO nhiều kích thước) bằng System.Drawing.
# Chạy: .\scripts\make-icons.ps1
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root "src-tauri\icons"
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

function New-RoundedPath([float]$size, [float]$radius) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $path.AddArc(0, 0, $d, $d, 180, 90)
    $path.AddArc($size - $d, 0, $d, $d, 270, 90)
    $path.AddArc($size - $d, $size - $d, $d, $d, 0, 90)
    $path.AddArc(0, $size - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

# Master 1024x1024: nền gradient tím, ngôi sao 4 cánh trắng (biểu tượng "Aura").
$size = 1024
$master = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($master)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

$bgPath = New-RoundedPath $size 224
$bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(0, 0)),
    (New-Object System.Drawing.Point($size, $size)),
    [System.Drawing.ColorTranslator]::FromHtml("#8B5CF6"),
    [System.Drawing.ColorTranslator]::FromHtml("#4C1D95")
)
$g.FillPath($bgBrush, $bgPath)

# Vệt sáng mềm ở góc trên trái.
$glow = New-Object System.Drawing.Drawing2D.GraphicsPath
$glow.AddEllipse(-260, -300, 900, 900)
$glowBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($glow)
$glowBrush.CenterColor = [System.Drawing.Color]::FromArgb(70, 255, 255, 255)
$glowBrush.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 255, 255, 255))
$g.FillPath($glowBrush, $glow)

# Ngôi sao 4 cánh.
$star = New-Object System.Drawing.Drawing2D.GraphicsPath
$cx = 512; $cy = 500
$tip = 300; $waist = 78
$star.AddPolygon(@(
    [System.Drawing.PointF]::new($cx, ($cy - $tip)),
    [System.Drawing.PointF]::new(($cx + $waist), ($cy - $waist)),
    [System.Drawing.PointF]::new(($cx + $tip), $cy),
    [System.Drawing.PointF]::new(($cx + $waist), ($cy + $waist)),
    [System.Drawing.PointF]::new($cx, ($cy + $tip)),
    [System.Drawing.PointF]::new(($cx - $waist), ($cy + $waist)),
    [System.Drawing.PointF]::new(($cx - $tip), $cy),
    [System.Drawing.PointF]::new(($cx - $waist), ($cy - $waist))
))
$shadow = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(45, 0, 0, 0))
$shadowMatrix = New-Object System.Drawing.Drawing2D.Matrix
$shadowMatrix.Translate(0, 14)
$starShadow = $star.Clone()
$starShadow.Transform($shadowMatrix)
$g.FillPath($shadow, $starShadow)
$g.FillPath([System.Drawing.Brushes]::White, $star)

$g.Dispose()

function Save-Resized([System.Drawing.Bitmap]$source, [int]$targetSize, [string]$path) {
    $bmp = New-Object System.Drawing.Bitmap($targetSize, $targetSize, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $gfx = [System.Drawing.Graphics]::FromImage($bmp)
    $gfx.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $gfx.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $gfx.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $gfx.DrawImage($source, 0, 0, $targetSize, $targetSize)
    $gfx.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

Save-Resized $master 32 (Join-Path $outDir "32x32.png")
Save-Resized $master 128 (Join-Path $outDir "128x128.png")
Save-Resized $master 256 (Join-Path $outDir "128x128@2x.png")
Save-Resized $master 512 (Join-Path $outDir "icon.png")

# ICO chứa nhiều kích thước dưới dạng PNG (Windows Vista+).
$icoSizes = @(16, 24, 32, 48, 64, 128, 256)
$pngData = @()
foreach ($s in $icoSizes) {
    $bmp = New-Object System.Drawing.Bitmap($s, $s, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $gfx = [System.Drawing.Graphics]::FromImage($bmp)
    $gfx.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $gfx.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $gfx.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $gfx.DrawImage($master, 0, 0, $s, $s)
    $gfx.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    $pngData += ,$ms.ToArray()
    $ms.Dispose()
}

$icoPath = Join-Path $outDir "icon.ico"
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]$icoSizes.Count)
$offset = 6 + 16 * $icoSizes.Count
for ($i = 0; $i -lt $icoSizes.Count; $i++) {
    $s = $icoSizes[$i]
    $bw.Write([Byte]$(if ($s -ge 256) { 0 } else { $s }))
    $bw.Write([Byte]$(if ($s -ge 256) { 0 } else { $s }))
    $bw.Write([Byte]0)
    $bw.Write([Byte]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]32)
    $bw.Write([UInt32]$pngData[$i].Length)
    $bw.Write([UInt32]$offset)
    $offset += $pngData[$i].Length
}
foreach ($data in $pngData) { $bw.Write($data) }
$bw.Flush()
$bw.Dispose()
$fs.Dispose()
$master.Dispose()

Write-Host "Đã tạo icon trong $outDir"
Get-ChildItem $outDir | Select-Object Name, Length
