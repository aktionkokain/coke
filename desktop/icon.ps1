# Windows application icons store a directory followed by PNG-encoded frames.
Add-Type -AssemblyName System.Drawing
$img=[Drawing.Image]::FromFile((Resolve-Path coke_bottle.png).Path)
$frames=@(16,24,32,48,64,128,256)
$output=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PWD 'Coke.ico')))
try {
    $output.Write([uint16]0); $output.Write([uint16]1); $output.Write([uint16]$frames.Count)
    $offset=6+16*$frames.Count
    foreach($n in $frames){
        $bitmap=[Drawing.Bitmap]::new($n,$n)
        $canvas=[Drawing.Graphics]::FromImage($bitmap)
        $canvas.InterpolationMode='HighQualityBicubic'
        $canvas.DrawImage($img,0,0,$n,$n)
        $buf=[IO.MemoryStream]::new()
        $bitmap.Save($buf,[Drawing.Imaging.ImageFormat]::Png)
        $output.Write([byte]($n%256));$output.Write([byte]($n%256));$output.Write([uint16]0)
        $output.Write([uint16]1);$output.Write([uint16]32)
        $output.Write([int]$buf.Length);$output.Write([int]$offset)
        $next=$output.BaseStream.Position
        $output.BaseStream.Position=$offset
        $output.Write($buf.ToArray())
        $offset+=$buf.Length
        $output.BaseStream.Position=$next
        $buf.Dispose();$canvas.Dispose();$bitmap.Dispose()
    }
} finally {$img.Dispose();$output.Dispose()}
