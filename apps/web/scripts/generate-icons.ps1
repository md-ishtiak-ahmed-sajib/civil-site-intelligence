param()

Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root 'public\icons'

foreach ($size in @(192, 512)) {
  $bitmap = [System.Drawing.Bitmap]::new($size, $size)
  $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
  $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
  $graphics.Clear([System.Drawing.ColorTranslator]::FromHtml('#124734'))

  $scale = $size / 512.0
  $lime = [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml('#d6f36b'))
  $white = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::White)
  $pen = [System.Drawing.Pen]::new([System.Drawing.Color]::White, 32 * $scale)
  $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
  $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

  $points = [System.Drawing.PointF[]]@(
    [System.Drawing.PointF]::new(82 * $scale, 368 * $scale),
    [System.Drawing.PointF]::new(202 * $scale, 108 * $scale),
    [System.Drawing.PointF]::new(269 * $scale, 256 * $scale),
    [System.Drawing.PointF]::new(320 * $scale, 163 * $scale),
    [System.Drawing.PointF]::new(431 * $scale, 368 * $scale)
  )
  $graphics.FillPolygon($lime, $points)
  $graphics.DrawLine($pen, 78 * $scale, 394 * $scale, 434 * $scale, 394 * $scale)
  $graphics.FillEllipse($white, 172 * $scale, 78 * $scale, 60 * $scale, 60 * $scale)

  $path = Join-Path $output "icon-$size.png"
  $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
  $pen.Dispose(); $lime.Dispose(); $white.Dispose(); $graphics.Dispose(); $bitmap.Dispose()
}
