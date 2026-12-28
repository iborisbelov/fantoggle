# Draws src\app.ico (the icon of the exe) with the same code that draws the tray icon.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
Add-Type -AssemblyName PresentationCore, WindowsBase, PresentationFramework, System.Drawing, System.Xaml
$code = (Get-Content -Raw -Encoding UTF8 "$root\src\Profile.cs", "$root\src\TrayIcon.cs") -replace 'static class TrayIcon', 'public static class TrayIcon'
$using = ($code | Select-String -AllMatches '(?m)^using .+;').Matches.Value | Sort-Object -Unique
$body = $code -replace '(?m)^using .+;', ''
$refs = [Windows.Media.Visual].Assembly.Location, [Windows.DependencyObject].Assembly.Location, [Drawing.Icon].Assembly.Location, [Xaml.XamlReader].Assembly.Location
Add-Type -TypeDefinition (($using + $body) -join "`n") -ReferencedAssemblies $refs

$frames = foreach ($size in 16, 20, 24, 32, 48, 64, 256) {
    $png = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create([FanToggle.TrayIcon]::Render('Balanced', $false, $size)))
    $s = New-Object IO.MemoryStream
    $png.Save($s)
    , @($size, $s.ToArray())
}
$ico = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $ico
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $side = [byte]($f[0] % 256)
    $w.Write($side); $w.Write($side); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$f[1].Length); $w.Write([uint32]$offset)
    $offset += $f[1].Length
}
foreach ($f in $frames) { $w.Write([byte[]]$f[1]) }
[IO.File]::WriteAllBytes("$root\src\app.ico", $ico.ToArray())
Get-Item "$root\src\app.ico" | Select-Object Name, Length
