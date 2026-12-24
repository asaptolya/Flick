$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$tiles=@()
foreach($n in 16,24,32,48,64,128,256){
 $b=New-Object Drawing.Bitmap($n,$n);$g=[Drawing.Graphics]::FromImage($b)
 $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
 $g.Clear([Drawing.Color]::Transparent);$g.ScaleTransform($n/64.0,$n/64.0)
 $path=New-Object Drawing.Drawing2D.GraphicsPath
 $path.AddArc(1,1,16,16,180,90);$path.AddArc(47,1,16,16,270,90);$path.AddArc(47,47,16,16,0,90);$path.AddArc(1,47,16,16,90,90);$path.CloseFigure()
 $brush=New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(224,64,90));$g.FillPath($brush,$path)
 $accent=New-Object Drawing.Pen([Drawing.Color]::White,6.1)
 $accent.StartCap=$accent.EndCap=[Drawing.Drawing2D.LineCap]::Round;$accent.LineJoin=[Drawing.Drawing2D.LineJoin]::Round
 $g.DrawLines($accent,[Drawing.Point[]]@([Drawing.Point]::new(19,47),[Drawing.Point]::new(19,19),[Drawing.Point]::new(42,19)))
 $g.DrawLines($accent,[Drawing.Point[]]@([Drawing.Point]::new(35,12),[Drawing.Point]::new(43,19),[Drawing.Point]::new(35,26)))
 $g.DrawLine($accent,19,32,34,32)
 $mem=New-Object IO.MemoryStream;$b.Save($mem,[Drawing.Imaging.ImageFormat]::Png)
 $tiles+=,[pscustomobject]@{n=$n;data=$mem.ToArray()};$g.Dispose();$b.Dispose();$mem.Dispose();$accent.Dispose();$brush.Dispose();$path.Dispose()
}
$dest=Join-Path (Split-Path -Parent $PSScriptRoot) 'src\Flick\Flick.ico'
$stream=[IO.File]::Create($dest);$wr=New-Object IO.BinaryWriter($stream)
try{$wr.Write([uint16]0);$wr.Write([uint16]1);$wr.Write([uint16]$tiles.Count);$pos=6+16*$tiles.Count
 foreach($t in $tiles){$wh=if($t.n -eq 256){0}else{$t.n};$wr.Write([byte]$wh);$wr.Write([byte]$wh);$wr.Write([byte]0);$wr.Write([byte]0);$wr.Write([uint16]1);$wr.Write([uint16]32);$wr.Write([uint32]$t.data.Length);$wr.Write([uint32]$pos);$pos+=$t.data.Length}
 foreach($t in $tiles){$wr.Write([byte[]]$t.data)}
}finally{$wr.Dispose();$stream.Dispose()}

