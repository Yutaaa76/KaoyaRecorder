$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$b=[Drawing.Bitmap]::new(64,64)
$g=[Drawing.Graphics]::FromImage($b)
$g.SmoothingMode='AntiAlias'
$g.ScaleTransform(1.95,1.95)
$duck=[Drawing.Drawing2D.GraphicsPath]::new()
$duck.AddBezier(2,13,7,18,11,17,14,16)
$duck.AddBezier(14,16,9,8,15,2,21,3)
$duck.AddBezier(21,3,29,4,30,15,24,18)
$duck.AddBezier(24,18,29,24,23,29,14,29)
$duck.AddBezier(14,29,6,29,1,23,2,13)
$duck.CloseFigure()
$plumage=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(183,163,255))
$beak=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(255,179,121))
$wing=[Drawing.Pen]::new([Drawing.Color]::FromArgb(95,76,155),1.8)
$wing.StartCap=$wing.EndCap=[Drawing.Drawing2D.LineCap]::Round
$g.FillPath($plumage,$duck)
$g.FillPolygon($beak,[Drawing.Point[]]@([Drawing.Point]::new(26,10),[Drawing.Point]::new(32,12),[Drawing.Point]::new(30,15),[Drawing.Point]::new(25,15)))
$g.FillEllipse([Drawing.Brushes]::Black,21,8.5,3.3,3.3)
$g.DrawBezier($wing,8,20,10,24,14,24,18,21)
$ico=[Drawing.Icon]::FromHandle($b.GetHicon())
$st=[IO.File]::Create((Join-Path $PSScriptRoot 'logo.ico'))
try{$ico.Save($st)}finally{$st.Dispose();$ico.Dispose();$g.Dispose();$duck.Dispose();$wing.Dispose();$beak.Dispose();$plumage.Dispose();$b.Dispose()}
