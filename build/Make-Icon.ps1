$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$assets = Join-Path $PSScriptRoot '../src/JonhFlow/Assets'
$source = [Drawing.Image]::FromFile((Resolve-Path "$assets/JonaAutomation-icon.png"))
$sizes = 16, 20, 24, 32, 40, 48, 64, 96, 128, 256
$frames = foreach ($size in $sizes) {
    $bitmap = New-Object Drawing.Bitmap $size,$size
    $canvas = [Drawing.Graphics]::FromImage($bitmap)
    $canvas.InterpolationMode = 'HighQualityBicubic'
    $canvas.PixelOffsetMode = 'HighQuality'
    $scale = [Math]::Min($size/$source.Width, $size/$source.Height)
    $w = [int]($source.Width*$scale)
    $h = [int]($source.Height*$scale)
    $canvas.DrawImage($source, [int](($size-$w)/2), [int](($size-$h)/2), $w, $h)
    $stream = New-Object IO.MemoryStream
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    ,$stream.ToArray()
    $stream.Dispose()
    $canvas.Dispose()
    $bitmap.Dispose()
}
$source.Dispose()
$output = [IO.BinaryWriter]::new([IO.File]::Create("$assets/JonaAutomation.ico"))
try {
    $output.Write([uint16]0)
    $output.Write([uint16]1)
    $output.Write([uint16]$sizes.Count)
    $offset = 6 + 16*$sizes.Count
    for ($i=0; $i -lt $sizes.Count; $i++) {
        $side = [byte]($sizes[$i] % 256)
        $output.Write($side)
        $output.Write($side)
        $output.Write([uint16]0)
        $output.Write([uint16]1)
        $output.Write([uint16]32)
        $output.Write([uint32]$frames[$i].Length)
        $output.Write([uint32]$offset)
        $offset += $frames[$i].Length
    }
    foreach ($frame in $frames) { $output.Write([byte[]]$frame) }
} finally { $output.Dispose() }


