# Takes real pictures of the window from dist\FanToggleSetup.exe and puts them together for GitHub:
#   docs\window.png      the window alone
#   site\public\img      the windows and the share picture of the site
#   docs\fantoggle.png   three windows, the top of the README
#   docs\social.png      Settings, General, Social preview (upload by hand)
# Run .\build.ps1 first. The heading of social.png uses the site's font, so run npm install in site\ once.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$exe = "$root\dist\FanToggleSetup.exe"
$edge = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
$work = Join-Path ([IO.Path]::GetTempPath()) ('pictures-' + [guid]::NewGuid())
New-Item -ItemType Directory $work | Out-Null

function Get-Address([string]$path) { 'file:///' + ($path -replace '\\', '/') }

function Save-Window([string]$file, [string]$profile, [switch]$Dark, [string]$Language = 'en') {
    $list = '--shot', "`"$file`"", '--lang', $Language, '--profile', "`"$profile`""
    if ($Dark) { $list += '--dark' }
    Start-Process $exe -ArgumentList $list -Wait
    if (-not (Test-Path $file)) { throw "No picture for $profile" }
}

function Save-Page([string]$file, [int]$width, [int]$height, [int]$scale, [string]$html) {
    $page = "$work\page.html"
    [IO.File]::WriteAllText($page, "<!DOCTYPE html><meta charset=`"utf-8`"><style>*{box-sizing:border-box;margin:0}body{width:${width}px;height:${height}px;overflow:hidden}img{display:block}</style>$html")
    $run = Start-Process $edge -PassThru -ArgumentList '--headless', '--disable-gpu', '--hide-scrollbars', '--allow-file-access-from-files', "--force-device-scale-factor=$scale",
        "--window-size=$width,$height", '--default-background-color=00000000', "--user-data-dir=`"$work\profile`"", "--screenshot=`"$file`"", (Get-Address $page)
    if (-not $run.WaitForExit(30000)) { $run.Kill(); throw 'Edge did not finish' }
}

try {
    Save-Window "$work\eco.png" 'Eco;Auto;0'
    Save-Window "$work\balanced.png" 'Balanced;Manual;2'
    Save-Window "$work\performance.png" 'Performance;Auto;0' -Dark
    Save-Window "$work\de.png" 'Eco;Manual;1' -Dark -Language de
    Save-Window "$work\ja.png" 'Balanced;Auto;0' -Language ja
    Copy-Item "$work\balanced.png" "$root\docs\window.png"
    $site = "$root\site\public\img"
    Copy-Item "$work\balanced.png" "$site\light.png"
    Copy-Item "$work\performance.png" "$site\dark.png"
    foreach ($name in 'eco', 'de', 'ja') { Copy-Item "$work\$name.png" "$site\$name.png" }

    Save-Page "$root\docs\fantoggle.png" 1100 440 2 @"
<style>
.stage{position:relative;height:100%;border-radius:32px;background:#f1f1f1;overflow:hidden}
.stage img{position:absolute;top:50%;left:50%;width:305px;border-radius:11px;box-shadow:0 12px 34px #0002;transform:translate(-50%,-50%) translateX(var(--x)) rotate(var(--r))}
.stage img:last-child{width:340px;--x:0px;--r:0deg}
</style>
<div class="stage"><img style="--x:-235px;--r:-5deg" src="$(Get-Address "$work\eco.png")"><img style="--x:235px;--r:5deg" src="$(Get-Address "$work\performance.png")"><img src="$(Get-Address "$work\balanced.png")"></div>
"@

    $share = @"
<style>
@font-face{font-family:Onest;font-weight:100 900;src:url($(Get-Address "$root\site\node_modules\@fontsource-variable\onest\files\onest-latin-wght-normal.woff2"))}
body{display:grid;grid-template-columns:1fr 520px;background:#fff;color:#111;font:28px/1.45 Onest,Segoe UI,sans-serif}
.words{align-self:center;padding-left:72px}
.logo{display:flex;align-items:center;gap:16px;font-size:36px;font-weight:600}
h1{margin:26px 0 22px;font-size:84px;line-height:1.06;letter-spacing:-.035em}
p{color:#555;max-width:20em}
.window{display:grid;place-items:center;background:linear-gradient(140deg,#bfe0ff,#ffd9c9)}
.window img{width:404px;border-radius:12px;box-shadow:0 20px 50px #0004}
</style>
<div class="words"><div class="logo"><img width="66" src="$(Get-Address "$root\src\app.svg")">FanToggle</div><h1>Quiet, steady or&nbsp;full power</h1><p>Modes and fans of your OMEN laptop, right by the clock.</p></div>
<div class="window"><img src="$(Get-Address "$work\balanced.png")"></div>
"@
    Save-Page "$root\docs\social.png" 1280 640 1 $share
    Save-Page "$work\share.png" 1200 630 1 ($share -replace '520px', '480px' -replace '84px', '80px' -replace '404px', '380px')
    Add-Type -AssemblyName System.Drawing
    $jpeg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
    $quality = [Drawing.Imaging.EncoderParameters]::new(1); $quality.Param[0] = [Drawing.Imaging.EncoderParameter]::new([Drawing.Imaging.Encoder]::Quality, [long]88)
    $picture = [Drawing.Image]::FromFile("$work\share.png"); $picture.Save("$site\share.jpg", $jpeg, $quality); $picture.Dispose()
    Get-Item "$root\docs\*.png", "$site\*.*" | Select-Object Name, Length
}
finally { Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue }
