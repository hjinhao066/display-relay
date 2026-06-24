# Generates Assets\app.ico — a rounded-square brand mark with a swap glyph.
Add-Type -AssemblyName System.Drawing

$sizes = 16,24,32,48,64,128,256
$pngs = @()

foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap($s, $s, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [math]::Max(1, [int]($s * 0.06))
    $rect = New-Object System.Drawing.Rectangle($pad, $pad, ($s - 2*$pad), ($s - 2*$pad))
    $radius = [int]($s * 0.22)
    $d = $radius * 2

    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    $c1 = [System.Drawing.Color]::FromArgb(255, 0x4C, 0x8D, 0xFF)
    $c2 = [System.Drawing.Color]::FromArgb(255, 0x2E, 0x6B, 0xE0)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, $c1, $c2, 90)
    $g.FillPath($brush, $path)

    # Swap glyph: two opposing arrows.
    $white = [System.Drawing.Color]::FromArgb(255, 255, 255, 255)
    $pen = New-Object System.Drawing.Pen($white, [math]::Max(1.0, $s * 0.07))
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $cx = $s / 2.0
    $w = $s * 0.30
    $yTop = $s * 0.40
    $yBot = $s * 0.60
    $head = $s * 0.09

    # top arrow -> right
    $g.DrawLine($pen, ($cx - $w), $yTop, ($cx + $w), $yTop)
    $g.DrawLine($pen, ($cx + $w - $head), ($yTop - $head), ($cx + $w), $yTop)
    $g.DrawLine($pen, ($cx + $w - $head), ($yTop + $head), ($cx + $w), $yTop)
    # bottom arrow <- left
    $g.DrawLine($pen, ($cx + $w), $yBot, ($cx - $w), $yBot)
    $g.DrawLine($pen, ($cx - $w + $head), ($yBot - $head), ($cx - $w), $yBot)
    $g.DrawLine($pen, ($cx - $w + $head), ($yBot + $head), ($cx - $w), $yBot)

    $g.Dispose()

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += ,($ms.ToArray())
    $bmp.Dispose()
}

# Assemble ICO container (PNG-compressed entries).
$outDir = Join-Path $PSScriptRoot '..\src\Assets'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$outPath = Join-Path $outDir 'app.ico'
$fs = [System.IO.File]::Create($outPath)
$bw = New-Object System.IO.BinaryWriter($fs)

$count = $pngs.Count
$bw.Write([uint16]0)      # reserved
$bw.Write([uint16]1)      # type: icon
$bw.Write([uint16]$count) # image count

$offset = 6 + ($count * 16)
for ($i = 0; $i -lt $count; $i++) {
    $s = $sizes[$i]
    $bytes = $pngs[$i]
    $dim = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([byte]$dim)   # width
    $bw.Write([byte]$dim)   # height
    $bw.Write([byte]0)      # palette
    $bw.Write([byte]0)      # reserved
    $bw.Write([uint16]1)    # color planes
    $bw.Write([uint16]32)   # bpp
    $bw.Write([uint32]$bytes.Length)
    $bw.Write([uint32]$offset)
    $offset += $bytes.Length
}
foreach ($bytes in $pngs) { $bw.Write($bytes) }

$bw.Flush(); $bw.Close(); $fs.Close()
Write-Host "Wrote $outPath ($((Get-Item $outPath).Length) bytes, $count sizes)"
