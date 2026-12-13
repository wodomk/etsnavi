# Rysuje ikone programu (src\pc\app\etsnavi.ico): granatowy kwadrat, droga w perspektywie i strzalka nawigacji.
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot '..\src\pc\app\etsnavi.ico'
$sizes = 256, 64, 48, 32, 24, 16
$pngs = foreach ($n in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $n, $n
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $s = $n / 256.0
    # tlo: zaokraglony kwadrat
    $r = 48 * $s; $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddArc(0, 0, 2 * $r, 2 * $r, 180, 90); $p.AddArc($n - 2 * $r - 1, 0, 2 * $r, 2 * $r, 270, 90)
    $p.AddArc($n - 2 * $r - 1, $n - 2 * $r - 1, 2 * $r, 2 * $r, 0, 90); $p.AddArc(0, $n - 2 * $r - 1, 2 * $r, 2 * $r, 90, 90); $p.CloseFigure()
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 0), (New-Object System.Drawing.Point 0, $n), ([System.Drawing.Color]::FromArgb(36, 58, 112)), ([System.Drawing.Color]::FromArgb(16, 26, 56))
    $g.FillPath($bg, $p)
    # droga w perspektywie
    $road = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF (100 * $s), (40 * $s)), (New-Object System.Drawing.PointF (156 * $s), (40 * $s)),
        (New-Object System.Drawing.PointF (232 * $s), (250 * $s)), (New-Object System.Drawing.PointF (24 * $s), (250 * $s)))
    $g.FillPolygon((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(245, 170, 70))), $road)
    if ($n -ge 32) {
        $route = [System.Drawing.PointF[]]@(
            (New-Object System.Drawing.PointF (118 * $s), (40 * $s)), (New-Object System.Drawing.PointF (138 * $s), (40 * $s)),
            (New-Object System.Drawing.PointF (170 * $s), (250 * $s)), (New-Object System.Drawing.PointF (86 * $s), (250 * $s)))
        $g.FillPolygon((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(22, 62, 190))), $route)
    }
    # strzalka (pozycja ciezarowki)
    $arrow = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF (128 * $s), (118 * $s)), (New-Object System.Drawing.PointF (184 * $s), (222 * $s)),
        (New-Object System.Drawing.PointF (128 * $s), (196 * $s)), (New-Object System.Drawing.PointF (72 * $s), (222 * $s)))
    $g.FillPolygon([System.Drawing.Brushes]::White, $arrow)
    $g.DrawPolygon((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(16, 26, 56)), ([Math]::Max(1, 6 * $s))), $arrow)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , $ms.ToArray()
}
# plik ICO z obrazkami PNG (Windows Vista+)
$f = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $f
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $n = $sizes[$i]; $b = if ($n -ge 256) { 0 } else { $n }
    $w.Write([byte]$b); $w.Write([byte]$b); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32); $w.Write([UInt32]$pngs[$i].Length); $w.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($png in $pngs) { $w.Write($png) }
[System.IO.File]::WriteAllBytes($out, $f.ToArray())
Write-Output "zapisano $out"
