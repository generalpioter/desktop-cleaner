# Draws the Desktop Cleaner icon and writes app.ico (16, 24, 32, 48 as bitmaps + 256 as PNG).
param([string]$Out = "app.ico")
Add-Type -AssemblyName System.Drawing

function Draw-Icon([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)

    # rounded blue tile
    $r = [Math]::Max(2, $s * 0.22)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $w = $s - 1
    $path.AddArc(0, 0, $r, $r, 180, 90); $path.AddArc($w - $r, 0, $r, $r, 270, 90)
    $path.AddArc($w - $r, $w - $r, $r, $r, 0, 90); $path.AddArc(0, $w - $r, $r, $r, 90, 90); $path.CloseFigure()
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 0), (New-Object System.Drawing.Point 0, $s), ([System.Drawing.Color]::FromArgb(59, 130, 246)), ([System.Drawing.Color]::FromArgb(29, 78, 216))
    $g.FillPath($grad, $path)

    # monitor
    $white = [System.Drawing.Brushes]::White
    $g.FillRectangle($white, [float]($s * 0.16), [float]($s * 0.20), [float]($s * 0.68), [float]($s * 0.46))
    $screen = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(219, 234, 254))
    $b = [Math]::Max(1, $s * 0.05)
    $g.FillRectangle($screen, [float]($s * 0.16 + $b), [float]($s * 0.20 + $b), [float]($s * 0.68 - 2 * $b), [float]($s * 0.46 - 2 * $b))
    # stand
    $g.FillRectangle($white, [float]($s * 0.44), [float]($s * 0.66), [float]($s * 0.12), [float]($s * 0.10))
    $g.FillRectangle($white, [float]($s * 0.30), [float]($s * 0.76), [float]($s * 0.40), [float]([Math]::Max(1, $s * 0.06)))

    # green check mark on the screen
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(22, 163, 74)), ([float]([Math]::Max(1.5, $s * 0.085)))
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $pts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF ($s * 0.33), ($s * 0.43)),
        (New-Object System.Drawing.PointF ($s * 0.45), ($s * 0.54)),
        (New-Object System.Drawing.PointF ($s * 0.67), ($s * 0.31)))
    $g.DrawLines($pen, $pts)
    $g.Dispose()
    return $bmp
}

function Get-DibBytes($bmp) {
    $s = $bmp.Width
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter $ms
    $bw.Write([int]40); $bw.Write([int]$s); $bw.Write([int]($s * 2)); $bw.Write([int16]1); $bw.Write([int16]32)
    $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0)
    for ($y = $s - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $s; $x++) {
            $c = $bmp.GetPixel($x, $y)
            $bw.Write([byte]$c.B); $bw.Write([byte]$c.G); $bw.Write([byte]$c.R); $bw.Write([byte]$c.A)
        }
    }
    $maskRow = [int]([Math]::Floor(($s + 31) / 32) * 4)
    $bw.Write((New-Object byte[] ($maskRow * $s)))
    $bw.Flush()
    return $ms.ToArray()
}

$frames = @()
foreach ($size in 16, 24, 32, 48) { $frames += , @($size, (Get-DibBytes (Draw-Icon $size))) }
$big = Draw-Icon 256
$pngStream = New-Object System.IO.MemoryStream
$big.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
$frames += , @(256, $pngStream.ToArray())

$ico = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $ico
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $dim = if ($f[0] -ge 256) { 0 } else { $f[0] }
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$f[1].Length); $w.Write([int]$offset)
    $offset += $f[1].Length
}
foreach ($f in $frames) { $w.Write([byte[]]$f[1]) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path (Get-Location) $Out), $ico.ToArray())
$big.Save((Join-Path (Get-Location) "icon-preview.png"), [System.Drawing.Imaging.ImageFormat]::Png)
"wrote $Out ($($ico.Length) bytes)"

