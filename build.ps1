# Builds the program with the C# compiler that ships with Windows. Nothing is downloaded.
#   .\build.ps1         runs the tests and builds dist\<name>Setup.exe
#   .\build.ps1 -Test   runs the tests only
param([switch]$Test)
$ErrorActionPreference = 'Stop'

$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$csc = "$net\csc.exe"
$src = Join-Path $PSScriptRoot 'src'
$out = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $out | Out-Null

$core = 'Brand.cs', 'Text.cs', 'Profile.cs', 'Bios.cs', 'Settings.cs', 'EcoLimits.cs', 'Controller.cs', 'HubWatch.cs' | ForEach-Object { Join-Path $src $_ }
$lang = Get-ChildItem (Join-Path $src 'lang') -Filter *.txt | ForEach-Object { "/resource:$($_.FullName),lang.$($_.Name)" }
$tests = Join-Path $out 'Tests.exe'
& $csc /nologo /warnaserror+ /platform:x64 /target:exe "/out:$tests" /r:System.Management.dll $lang $core (Join-Path $PSScriptRoot 'tests\Tests.cs')
if ($LASTEXITCODE) { throw 'Tests did not compile' }
& $tests
if ($LASTEXITCODE) { throw 'Tests failed' }
Remove-Item $tests
if ($Test) { return }

$refs = 'System.Management.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'Microsoft.CSharp.dll', 'System.Xaml.dll',
        "$net\WPF\PresentationFramework.dll", "$net\WPF\PresentationCore.dll", "$net\WPF\WindowsBase.dll" | ForEach-Object { "/r:$_" }
$name = (Select-String -Path "$src\Brand.cs" -Pattern 'Id = "(\w+)"').Matches[0].Groups[1].Value
$exe = Join-Path $out ($name + 'Setup.exe')
& $csc /nologo /warnaserror+ /optimize+ /platform:x64 /target:winexe "/out:$exe" "/win32manifest:$src\app.manifest" "/win32icon:$src\app.ico" `
    "/resource:$src\Theme.xaml,Theme.xaml" "/resource:$src\Flyout.xaml,Flyout.xaml" "/resource:$src\Setup.xaml,Setup.xaml" "/resource:$src\app.png,app.png" $lang $refs (Get-ChildItem $src -Filter *.cs | ForEach-Object FullName)
if ($LASTEXITCODE) { throw 'The program did not compile' }
Get-Item $exe | Select-Object Name, Length, LastWriteTime
