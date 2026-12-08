# Builds the native tap DLL (MichelMichels.AI.Taskbar.Tap) with MSBuild.
# The .NET project copies the result from artifacts\native\x64 next to its exe.
#
#   .\build-native.ps1            # Release
#   .\build-native.ps1 -Configuration Debug
param([string]$Configuration = "Release")

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (-not (Test-Path $vswhere))
{
    throw "vswhere not found. Install Visual Studio with the 'Desktop development with C++' workload."
}

$msbuild = & $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild)
{
    throw "MSBuild not found. Install the 'Desktop development with C++' workload."
}

$project = Join-Path $root "src\MichelMichels.AI.Taskbar.Tap\MichelMichels.AI.Taskbar.Tap.vcxproj"
& $msbuild $project /p:Configuration=$Configuration /p:Platform=x64 "/p:SolutionDir=$root\" /nologo /v:minimal
if ($LASTEXITCODE -ne 0)
{
    throw "Native build failed with exit code $LASTEXITCODE."
}

Write-Host "Native DLL: $root\artifacts\native\x64\MichelMichels.AI.Taskbar.Tap.dll"
