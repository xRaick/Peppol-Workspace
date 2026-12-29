$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$root=Split-Path $PSScriptRoot -Parent
$stream=[IO.File]::OpenRead((Join-Path $root 'src/Peppol.Desktop/Assets/Peppol.xaml'))
try {$image=[Windows.Markup.XamlReader]::Load($stream)}finally{$stream.Dispose()}
$frames=@()
foreach($size in @(16,20,24,32,40,48,64,128,256)){
    $visual=New-Object Windows.Media.DrawingVisual
    $drawing=$visual.RenderOpen()
    try {$drawing.DrawImage($image,(New-Object Windows.Rect(0,0,$size,$size)))}finally{$drawing.Close()}
    $bitmap=New-Object Windows.Media.Imaging.RenderTargetBitmap($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder=New-Object Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $memory=New-Object IO.MemoryStream
    $encoder.Save($memory)
    $frames+=@{Size=$size;Bytes=$memory.ToArray()};$memory.Dispose()
}
$path=Join-Path $root 'src/Peppol.Desktop/Assets/Peppol.ico'
$output=[IO.File]::Create($path);$writer=New-Object IO.BinaryWriter($output)
try {
    $writer.Write([UInt16]0);$writer.Write([UInt16]1);$writer.Write([UInt16]$frames.Count);$offset=6+16*$frames.Count
    foreach($frame in $frames){$dimension=if($frame.Size -eq 256){0}else{$frame.Size};$writer.Write([byte]$dimension);$writer.Write([byte]$dimension);$writer.Write([byte]0);$writer.Write([byte]0);$writer.Write([UInt16]1);$writer.Write([UInt16]32);$writer.Write([UInt32]$frame.Bytes.Length);$writer.Write([UInt32]$offset);$offset+=$frame.Bytes.Length}
    foreach($frame in $frames){$writer.Write([byte[]]$frame.Bytes)}
}finally{$writer.Dispose();$output.Dispose()}
Write-Output "Created multi-resolution icon: $path"
