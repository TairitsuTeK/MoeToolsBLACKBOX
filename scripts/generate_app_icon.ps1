# 生成 MoeTools BLACKBOX 应用图标：
# 深色「黑盒」圆角底板 + 水色渐变光环 + 白色工具箱 + 星芒（与 Moe 系列水色系图标风格统一）。
# 输出：desktop\MoeToolsBLACKBOX\Assets\app.ico（16/24/32/48/64/128/256，PNG 压缩帧）
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot
$assets = Join-Path $root 'desktop\MoeToolsBLACKBOX\Assets'
New-Item -ItemType Directory -Force -Path $assets | Out-Null
$icoPath = Join-Path $assets 'app.ico'

function New-RoundedPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-SparklePath([single]$cx, [single]$cy, [single]$r) {
    # 四角星芒：凹边贝塞尔
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $k = 0.16 * $r
    $p.AddBezier($cx, ($cy - $r), ($cx + $k), ($cy - $k), ($cx + $k), ($cy - $k), ($cx + $r), $cy)
    $p.AddBezier(($cx + $r), $cy, ($cx + $k), ($cy + $k), ($cx + $k), ($cy + $k), $cx, ($cy + $r))
    $p.AddBezier($cx, ($cy + $r), ($cx - $k), ($cy + $k), ($cx - $k), ($cy + $k), ($cx - $r), $cy)
    $p.AddBezier(($cx - $r), $cy, ($cx - $k), ($cy - $k), ($cx - $k), ($cy - $k), $cx, ($cy - $r))
    $p.CloseFigure()
    return $p
}

function Draw-Icon([System.Drawing.Graphics]$g, [single]$s) {
    $t = [single]($s / 256.0)
    $g.ScaleTransform($t, $t)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality

    # 深色圆角底板（黑盒）
    $bgPath = New-RoundedPath 4 4 248 248 58
    $bgRect = New-Object System.Drawing.RectangleF(0, 0, 256, 256)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($bgRect, [System.Drawing.Color]::FromArgb(255, 11, 22, 31), [System.Drawing.Color]::FromArgb(255, 26, 56, 80), [single]45)
    $g.FillPath($bgBrush, $bgPath)

    # 左上青色柔光 + 右下靛蓝柔光（裁剪在底板内）
    $g.SetClip($bgPath, [System.Drawing.Drawing2D.CombineMode]::Intersect)
    $glow1 = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glow1.AddEllipse(-70, -90, 300, 280)
    $pgb1 = New-Object System.Drawing.Drawing2D.PathGradientBrush($glow1)
    $pgb1.CenterColor = [System.Drawing.Color]::FromArgb(95, 95, 214, 245)
    $pgb1.SurroundColors = [System.Drawing.Color[]]@([System.Drawing.Color]::FromArgb(0, 95, 214, 245))
    $g.FillPath($pgb1, $glow1)
    $glow2 = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glow2.AddEllipse(90, 120, 280, 260)
    $pgb2 = New-Object System.Drawing.Drawing2D.PathGradientBrush($glow2)
    $pgb2.CenterColor = [System.Drawing.Color]::FromArgb(80, 123, 140, 255)
    $pgb2.SurroundColors = [System.Drawing.Color[]]@([System.Drawing.Color]::FromArgb(0, 123, 140, 255))
    $g.FillPath($pgb2, $glow2)

    # 水色渐变描边环
    $ringRect = New-Object System.Drawing.RectangleF(0, 0, 256, 256)
    $ringBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($ringRect, [System.Drawing.Color]::FromArgb(255, 99, 216, 244), [System.Drawing.Color]::FromArgb(255, 124, 142, 255), [single]45)
    $ringPen = New-Object System.Drawing.Pen($ringBrush, 5)
    $ringPath = New-RoundedPath 12 12 232 232 50
    $g.DrawPath($ringPen, $ringPath)
    $g.ResetClip()

    # 工具箱提手
    $whitePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 246, 251, 255), 15)
    $whitePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $whitePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawArc($whitePen, 91, 64, 74, 88, 180, 180)

    # 工具箱箱体
    $bodyPath = New-RoundedPath 57 111 142 88 23
    $bodyRect = New-Object System.Drawing.RectangleF(57, 108, 142, 94)
    $bodyBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($bodyRect, [System.Drawing.Color]::FromArgb(255, 255, 255, 255), [System.Drawing.Color]::FromArgb(255, 217, 236, 248), [single]90)
    $g.FillPath($bodyBrush, $bodyPath)

    # 箱体上的渐变锁扣
    $latchPath = New-RoundedPath 111 141 34 24 8
    $latchRect = New-Object System.Drawing.RectangleF(111, 141, 34, 24)
    $latchBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($latchRect, [System.Drawing.Color]::FromArgb(255, 63, 187, 221), [System.Drawing.Color]::FromArgb(255, 108, 136, 250), [single]0)
    $g.FillPath($latchBrush, $latchPath)
    $dotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(220, 255, 255, 255))
    $g.FillEllipse($dotBrush, 123, 148, 10, 10)

    # 右上方星芒 + 左上小圆点
    $sparkPath = New-SparklePath 194 76 34
    $g.FillPath([System.Drawing.Brushes]::White, $sparkPath)
    $g.FillEllipse([System.Drawing.Brushes]::White, 58, 61, 11, 11)
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$frames = New-Object System.Collections.ArrayList
foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap($s, $s, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear([System.Drawing.Color]::Transparent)
    Draw-Icon $g $s
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    [void]$frames.Add(@($s, $ms.ToArray()))
    if ($s -eq 256) { $bmp.Save((Join-Path $assets 'app-preview.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    $bmp.Dispose()
}

$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($fr in $frames) {
    $s = [int]$fr[0]
    $bytes = [byte[]]$fr[1]
    if ($s -ge 256) { $wb = [byte]0 } else { $wb = [byte]$s }
    $bw.Write($wb); $bw.Write($wb)
    $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$bytes.Length); $bw.Write([UInt32]$offset)
    $offset += $bytes.Length
}
foreach ($fr in $frames) { $bw.Write([byte[]]$fr[1]) }
$bw.Close()
$fs.Close()
Write-Output ("wrote " + $icoPath + " (" + (Get-Item -LiteralPath $icoPath).Length + " bytes)")
