# Turns src\app.svg into src\app.ico (icon of the exe) and src\app.png (setup window).
# Edge, which every Windows has, draws the picture once in a large size; the smaller ones are scaled down from it.
$ErrorActionPreference = 'Stop'
$src = Join-Path (Split-Path $PSScriptRoot) 'src'
Add-Type -AssemblyName System.Drawing
$edge = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
$work = Join-Path ([IO.Path]::GetTempPath()) ('icon-' + [guid]::NewGuid())
New-Item -ItemType Directory $work | Out-Null
try {
    $page = "$work\page.html"; $shot = "$work\shot.png"
    [IO.File]::WriteAllText($page, '<style>html,body{margin:0;background:transparent}svg{display:block;width:1024px;height:1024px}</style>' + [IO.File]::ReadAllText("$src\app.svg"))
    $run = Start-Process $edge -PassThru -ArgumentList '--headless', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1', '--window-size=1024,1024',
        '--default-background-color=00000000', "--user-data-dir=`"$work\profile`"", "--screenshot=`"$shot`"", "file:///$($page -replace '\\', '/')"
    if (-not $run.WaitForExit(30000)) { $run.Kill(); throw 'Edge did not finish' }
    $big = [Drawing.Bitmap]::FromFile($shot)
    if ($big.Width -ne 1024 -or $big.Height -ne 1024) { throw "Unexpected size $($big.Width) x $($big.Height)" }

    function Resize($from, [int]$size) {
        $to = [Drawing.Bitmap]::new($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [Drawing.Graphics]::FromImage($to)
        $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingMode = 'SourceCopy'
        $edges = [Drawing.Imaging.ImageAttributes]::new(); $edges.SetWrapMode('TileFlipXY')
        $g.DrawImage($from, [Drawing.Rectangle]::new(0, 0, $size, $size), 0, 0, $from.Width, $from.Height, 'Pixel', $edges)
        $g.Dispose(); $to
    }
    $frames = foreach ($size in 16, 20, 24, 32, 40, 48, 64, 128, 256) {
        $now = $big
        while ($now.Width -ge 4 * $size) { $now = Resize $now ($now.Width / 2) } # halving keeps small sizes crisp
        $s = [IO.MemoryStream]::new(); (Resize $now $size).Save($s, [Drawing.Imaging.ImageFormat]::Png)
        , @($size, $s.ToArray())
    }
    $big.Dispose()
    [IO.File]::WriteAllBytes("$src\app.png", $frames[-1][1])
    $ico = [IO.MemoryStream]::new(); $w = [IO.BinaryWriter]::new($ico)
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$frames.Count)
    $offset = 6 + 16 * $frames.Count
    foreach ($f in $frames) {
        $side = [byte]($f[0] % 256)
        $w.Write($side); $w.Write($side); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
        $w.Write([uint32]$f[1].Length); $w.Write([uint32]$offset); $offset += $f[1].Length
    }
    foreach ($f in $frames) { $w.Write([byte[]]$f[1]) }
    [IO.File]::WriteAllBytes("$src\app.ico", $ico.ToArray())
    Get-Item "$src\app.ico", "$src\app.png" | Select-Object Name, Length
}
finally { Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue }
