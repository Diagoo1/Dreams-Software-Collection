# Builds the one EXE into artifacts, and the tests; what is only for measuring goes into .work. Usage: pwsh tools\build.ps1 [-Test] [-Measure]
param([switch]$Test, [switch]$Measure, [string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$msbuild = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -prerelease -requires Microsoft.Component.MSBuild -find 'MSBuild\**\amd64\MSBuild.exe' | Select-Object -First 1
if (!$msbuild) { throw 'Visual Studio was not found.' }
$project = if ($Test) { "$root\src\Dreams.Tests\Dreams.Tests.csproj" } else { "$root\src\Dreams.App\Dreams.App.csproj" }
& $msbuild $project -restore -t:Build -m:2 -nodeReuse:false -v:q -nologo "-p:Configuration=$Configuration" -p:RoslynCompilerType=Framework "-p:Measure=$("$Measure".ToLower())" -clp:ErrorsOnly
if ($LASTEXITCODE) { throw 'The build failed.' }
if ($Test) { & "$root\src\Dreams.Tests\bin\$Configuration\net462\Dreams.Tests.exe"; exit $LASTEXITCODE }
if ($Measure) { New-Item -ItemType Directory -Force "$root\.work\measure" | Out-Null; Copy-Item "$root\src\Dreams.App\bin\Measure\net462\Dreams.exe" "$root\.work\measure\Dreams.exe" -Force; exit }
New-Item -ItemType Directory -Force "$root\artifacts" | Out-Null
Copy-Item "$root\src\Dreams.App\bin\$Configuration\net462\Dreams.exe" "$root\artifacts\Dreams.exe" -Force
Get-Item "$root\artifacts\Dreams.exe" | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 2) } }
