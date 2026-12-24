# A computer that does not exist, for the pictures: folders in the temporary folder and a test key in the registry.
# Usage: powershell -ExecutionPolicy Bypass -File tools\sample-data.ps1 [-Clean]     Only the measuring build with --fake looks there.
param([switch]$Clean)
$ErrorActionPreference = 'Stop'
$at = "$env:TEMP\DreamsSample"; $key = 'HKCU:\Software\DreamsFake'; $icons = "$PSScriptRoot\..\src\Dreams.App\Assets\Apps"
if ($Clean) { foreach ($x in $key, $at) { if (Test-Path $x) { Remove-Item -Recurse -Force $x } }; return }
if ((Test-Path $key) -or (Test-Path $at)) { throw 'There is sample data already: run it with -Clean first.' }
New-Item -ItemType Directory $at | Out-Null

# Small programs that do nothing and carry an icon
$csc = "$env:SystemRoot\Microsoft.NET\Framework\v4.0.30319\csc.exe"
Set-Content "$at\a.cs" 'class A { static void Main() { } }'
function Program($file, $icon) {
    New-Item -ItemType Directory -Force (Split-Path $file) | Out-Null
    $png = [IO.File]::ReadAllBytes("$icons\$icon.png"); $ico = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $ico
    $w.Write([byte[]](0, 0, 1, 0, 1, 0, 180, 180, 0, 0, 1, 0, 32, 0)); $w.Write([int]$png.Length); $w.Write([int]22); $w.Write($png); [IO.File]::WriteAllBytes("$at\a.ico", $ico.ToArray())
    & $csc -nologo -target:winexe "-out:$file" "-win32icon:$at\a.ico" "$at\a.cs"; if ($LASTEXITCODE) { throw $file }
}
$list = [ordered]@{
    'Browsers\Mozilla Firefox' = 'Mozilla.Firefox'; 'Browsers\Google Chrome' = 'Google.Chrome'
    'Media\VLC media player' = 'VideoLAN.VLC'; 'Media\Audacity' = 'Audacity.Audacity'; 'Media\Spotify' = 'Spotify.Spotify'
    'Gaming\Steam' = 'Valve.Steam'; 'Gaming\Epic Games Launcher' = 'EpicGames.EpicGamesLauncher'
    'Tools\7-Zip' = '7zip.7zip'; 'Tools\Everything' = 'voidtools.Everything'; 'Tools\ShareX' = 'ShareX.ShareX'
    'Design\Blender' = 'BlenderFoundation.Blender'; 'Design\Krita' = 'KDE.Krita'
}
foreach ($n in $list.Keys) { Program "$at\Programs\$n.exe" $list[$n]; Set-Content "$at\Programs\$n.args.txt" '/S' }

# A winget that answers and installs nothing: the program of the tests
$tests = "$PSScriptRoot\..\src\Dreams.Tests\bin\Release\net462"
Copy-Item "$tests\Dreams.Tests.exe" "$at\winget.exe"; Copy-Item "$tests\Dreams.Core.dll" $at

# What there is to clean
$old = (Get-Date).AddDays(-20)
function Junk($path, $mb) { $x = "$at\$path"; New-Item -ItemType Directory -Force (Split-Path $x) | Out-Null; $s = [IO.File]::Create($x); $s.SetLength($mb * 1MB); $s.Close(); $i = Get-Item $x; $i.LastWriteTime = $old; $i.CreationTime = $old }
Junk 'local\Temp\a\b.tmp' 640; Junk 'local\CrashDumps\x.dmp' 85; Junk 'windows\Temp\w.tmp' 210
Junk 'local\D3DSCache\a\b.bin' 420; Junk 'local\NVIDIA\DXCache\q.bin' 380; Junk 'local\Steam\htmlcache\Cache\1' 260
Junk 'local\Google\Chrome\User Data\Default\Cache\Cache_Data\1' 730; Junk 'local\Microsoft\Edge\User Data\Default\Cache\Cache_Data\1' 410
Junk 'roaming\discord\Cache\Cache_Data\1' 340; Junk 'roaming\Code\CachedData\1' 190

# What starts with Windows
$run = "$key\user\Software\Microsoft\Windows\CurrentVersion\Run"; New-Item -Force $run | Out-Null
foreach ($n in 'Discord|Discord.Discord', 'Steam|Valve.Steam', 'Spotify|Spotify.Spotify', 'OBS Studio|OBSProject.OBSStudio') { $p = $n.Split('|'); Program "$at\$($p[0]).exe" $p[1]; Set-ItemProperty $run $p[0] "$at\$($p[0]).exe" }

# What was done before
$lines = @(); function Did($hours, $kind, $target, $name, $before = '', $after = '') {
    $when = (Get-Date).ToUniversalTime().AddHours(-$hours).Ticks; $script:lines += (@('change', [guid]::NewGuid().ToString('N'), "$when", $kind, $target, $name, $before, $after) | ForEach-Object { [Uri]::EscapeDataString($_) }) -join "`t" }
Did 172 Installed 'Mozilla.Firefox' 'Mozilla Firefox'; Did 171.8 Installed 'VideoLAN.VLC' 'VLC media player'; Did 171.6 Installed '7zip.7zip' '7-Zip'
Did 50 Tweak NoAdId NoAdId off on; Did 49.9 Tweak FileExtensions FileExtensions off on; Did 49.8 Tweak EndTask EndTask off on; Did 49.2 Startup 'Spotify' 'Spotify' on off
Did 26 Clean Temp '' '' '1503238553'; Did 25.9 Clean Shaders '' '' '838860800'; Did 25 Care Drives
Did 1.6 Installed 'Discord.Discord' 'Discord'; Did 1.2 Dns 'sample' 'Cloudflare' '' '1.1.1.1,1.0.0.1|'; Did 0.6 Tweak NoWebSearch NoWebSearch off on; Did 0.4 Tweak ClockSeconds ClockSeconds off on
Set-Content "$at\history.txt" $lines
