param(
    [string]$BuildDir = "$PSScriptRoot\..\.icon-build"
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$null = New-Item -ItemType Directory -Force -Path $BuildDir

# ---- helpers -------------------------------------------------------------
function C([int]$a, [int]$r, [int]$g, [int]$b) { [System.Drawing.Color]::FromArgb($a, $r, $g, $b) }

function New-LGB([System.Drawing.PointF]$p1, [System.Drawing.PointF]$p2, [System.Drawing.Color]$c1, [System.Drawing.Color]$c2) {
    return New-Object System.Drawing.Drawing2D.LinearGradientBrush($p1, $p2, $c1, $c2)
}

function New-RoundRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

# ---------------------------------------------------------------------------
# Master artwork, drawn in a 256 x 256 coordinate space and scaled to size.
# Concept: a dark rounded tile with four rounded block-arrows pointing out
# from the centre, each carrying W / A / S / D; a warm dot sits in the middle.
# ---------------------------------------------------------------------------
function Draw-Icon([System.Drawing.Graphics]$g, [int]$size, [bool]$withLetters) {
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAlias

    $g.ScaleTransform([single]($size / 256.0), [single]($size / 256.0))

    # --- tile -------------------------------------------------------------
    $tile = New-RoundRect 5 5 246 246 56
    $bg = New-LGB (New-Object System.Drawing.PointF(-30, -30)) (New-Object System.Drawing.PointF(300, 300)) (C 255 44 58 120) (C 255 8 10 24)
    $g.FillPath($bg, $tile)

    # central blue glow
    $glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glowPath.AddEllipse(24, 24, 208, 208)
    $pgb = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
    $pgb.CenterColor = C 105 56 189 248
    $pgb.SurroundColors = @((C 0 56 189 248))
    $g.FillPath($pgb, $tile)

    # border
    $borderPen = New-Object System.Drawing.Pen((C 52 255 255 255), 2.5)
    $g.DrawPath($borderPen, $tile)

    # --- arrow keycaps ----------------------------------------------------
    # Up arrow pointing to the top of the tile. Its inner edge is 20 px from
    # the centre so the four arrows and the centre dot keep clear gaps.
    $arrowPts = @(
        (New-Object System.Drawing.PointF(96, 58)),
        (New-Object System.Drawing.PointF(128, 26)),
        (New-Object System.Drawing.PointF(160, 58)),
        (New-Object System.Drawing.PointF(160, 108)),
        (New-Object System.Drawing.PointF(96, 108))
    )
    $arrowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $arrowPath.AddPolygon($arrowPts)

    $fillBrush = New-LGB (New-Object System.Drawing.PointF(128, 20)) (New-Object System.Drawing.PointF(128, 114)) (C 255 126 231 255) (C 255 44 128 246)
    $edgeBrush = New-Object System.Drawing.SolidBrush((C 255 44 128 246))
    $edgePen = New-Object System.Drawing.Pen($edgeBrush, 7)
    $edgePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $shadowBrush = New-Object System.Drawing.SolidBrush((C 70 0 0 0))
    $shadowPen = New-Object System.Drawing.Pen($shadowBrush, 7)
    $shadowPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $fontFamily = New-Object System.Drawing.FontFamily('Segoe UI')
    $font = New-Object System.Drawing.Font($fontFamily, 38, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
    $letterBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $letterShadow = New-Object System.Drawing.SolidBrush((C 90 0 20 70))

    $keys = @(
        @{ Angle = 0;   Ch = 'W' },
        @{ Angle = 270; Ch = 'A' },
        @{ Angle = 180; Ch = 'S' },
        @{ Angle = 90;  Ch = 'D' }
    )
    foreach ($k in $keys) {
        $st = $g.Save()
        $g.TranslateTransform(128, 128)
        $g.RotateTransform($k.Angle)
        $g.TranslateTransform(-128, -128)

        # drop shadow
        $g.TranslateTransform(0, 4)
        $g.FillPath($shadowBrush, $arrowPath)
        $g.DrawPath($shadowPen, $arrowPath)
        $g.TranslateTransform(0, -4)

        # body
        $g.FillPath($fillBrush, $arrowPath)
        $g.DrawPath($edgePen, $arrowPath)
        $g.Restore($st)
    }

    if ($withLetters) {
        # letters stay upright for readability; they sit in each arrow's body
        $positions = @(
            @{ Ch = 'W'; X = 128; Y = 86 },
            @{ Ch = 'A'; X = 86;  Y = 128 },
            @{ Ch = 'S'; X = 128; Y = 170 },
            @{ Ch = 'D'; X = 170; Y = 128 }
        )
        foreach ($p in $positions) {
            $r = New-Object System.Drawing.RectangleF(([single]($p.X - 32)), ([single]($p.Y - 26)), 64, 52)
            $rs = $r
            $rs.Offset([single]0.7, [single]1.6)
            $g.DrawString($p.Ch, $font, $letterShadow, $rs, $sf)
            $g.DrawString($p.Ch, $font, $letterBrush, $r, $sf)
        }
    }

    # --- centre accent dot -------------------------------------------------
    for ($i = 10; $i -ge 1; $i--) {
        $rr = 2.8 * $i
        $gg = New-Object System.Drawing.SolidBrush((C 15 255 170 60))
        $g.FillEllipse($gg, [single](128 - $rr), [single](128 - $rr), [single]($rr * 2), [single]($rr * 2))
    }

    $dotBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(128, 118)),
        (New-Object System.Drawing.PointF(128, 138)),
        (C 255 255 205 96), (C 255 255 132 32))
    $g.FillEllipse($dotBrush, 120, 120, 16, 16)
    $dotRim = New-Object System.Drawing.Pen((C 120 255 255 255), 1.6)
    $g.DrawEllipse($dotRim, 120, 120, 16, 16)
}

function Save-Icon([int]$size, [string]$name, [bool]$letters) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    Draw-Icon $g $size $letters
    $g.Dispose()

    $png = Join-Path $BuildDir "$name.png"
    $bmp.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)

    $rect = New-Object System.Drawing.Rectangle(0, 0, $size, $size)
    $data = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $bytes = New-Object byte[] ($size * $size * 4)
    for ($y = 0; $y -lt $size; $y++) {
        [System.Runtime.InteropServices.Marshal]::Copy([IntPtr]($data.Scan0.ToInt64() + $y * $data.Stride), $bytes, $y * $size * 4, $size * 4)
    }
    $bmp.UnlockBits($data)
    [System.IO.File]::WriteAllBytes((Join-Path $BuildDir "$name.raw"), $bytes)
    $bmp.Dispose()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
foreach ($s in $sizes) {
    $letters = $s -ge 48
    Save-Icon $s "icon_$s" $letters
}
# 512 master for docs / previews
Save-Icon 512 "icon_512" $true

# ---- preview sheet --------------------------------------------------------
$W = 900; $H = 500
$sheet = New-Object System.Drawing.Bitmap($W, $H, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$sg = [System.Drawing.Graphics]::FromImage($sheet)
$sg.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$sg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$sg.Clear((C 255 243 244 246))
$light = New-Object System.Drawing.SolidBrush((C 255 243 244 246))
$dark = New-Object System.Drawing.SolidBrush((C 255 32 32 36))
$sg.FillRectangle($dark, 450, 0, 450, $H)

function Place([string]$file, [int]$x, [int]$y, [int]$w) {
    $img = [System.Drawing.Image]::FromFile((Join-Path $BuildDir $file))
    $h = [int]($w * $img.Height / $img.Width)
    $sg.DrawImage($img, $x, $y, $w, $h)
    $img.Dispose()
    return $h
}

# left: large on light; right: large on dark
$null = Place 'icon_256.png' 40 40 256
$null = Place 'icon_256.png' 490 40 256

# small sizes row (light and dark), upscaled for readability
$sizesSmall = 64, 48, 40, 32, 24, 20, 16
$x = 40
foreach ($s in $sizesSmall) {
    $img = [System.Drawing.Image]::FromFile((Join-Path $BuildDir "icon_$s.png"))
    $sg.DrawImage($img, $x, 320, $s, $s)
    $img.Dispose()
    $x += $s + 8
}
$x = 490
foreach ($s in $sizesSmall) {
    $img = [System.Drawing.Image]::FromFile((Join-Path $BuildDir "icon_$s.png"))
    $sg.DrawImage($img, $x, 320, $s, $s)
    $img.Dispose()
    $x += $s + 8
}
# tiny row enlarged 4x to inspect 16/20/24/32
$x = 40
foreach ($s in 16, 20, 24, 32) {
    $img = [System.Drawing.Image]::FromFile((Join-Path $BuildDir "icon_$s.png"))
    $sg.DrawImage($img, $x, 410, $s * 2, $s * 2)
    $img.Dispose()
    $x += $s * 2 + 14
}
$x = 490
foreach ($s in 16, 20, 24, 32) {
    $img = [System.Drawing.Image]::FromFile((Join-Path $BuildDir "icon_$s.png"))
    $sg.DrawImage($img, $x, 410, $s * 2, $s * 2)
    $img.Dispose()
    $x += $s * 2 + 14
}
$sg.Dispose()
$sheet.Save((Join-Path $BuildDir 'preview.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$sheet.Dispose()
Write-Output "rendered to $BuildDir"
