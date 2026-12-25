<# Builds, tests and writes dist/Unvaled.zip, to extract into the game folder: the mod and BepInEx, copied from the game folder. Never touches the installed mod. #>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup.Version
if (-not (Select-String -Path "$root\src\Unvaled\Plugin.cs" -SimpleMatch "Version = `"$version`"")) { throw "Plugin.cs and Directory.Build.props have different versions" }

$game = (dotnet msbuild "$root\src\Unvaled\Unvaled.csproj" -getProperty:GamePath).Trim()
$loader = (Get-Item "$game\BepInEx\core\BepInEx.dll").VersionInfo.FileVersion
if ($loader -ne '5.4.23.2') { throw "lib\THIRD-PARTY.txt names BepInEx 5.4.23.2, but the game folder has $loader" }

dotnet build "$root\Unvaled.sln" -c Release -p:Deploy=false
if ($LASTEXITCODE) { throw 'build failed' }
dotnet test "$root\tests\Unvaled.Core.Tests" -c Release --no-build
if ($LASTEXITCODE) { throw 'tests failed' }

$files = @(
    'src\Unvaled\bin\Release\net472\Unvaled.dll', 'src\Unvaled\bin\Release\net472\Unvaled.Core.dll',
    'src\ValeSpeech\bin\Release\net472\ValeSpeech.exe',
    'lib\nvda\nvdaControllerClient.dll', 'lib\nvda\LICENSE-LGPL-2.1.txt', 'lib\THIRD-PARTY.txt',
    'README.md', 'CONTRIBUTING.md', 'docs\GUIDE.md')
$files += 'LICENSE'
New-Item -ItemType Directory -Force "$root\dist" | Out-Null
$zip = "$root\dist\Unvaled.zip"   # no version in the name: releases/latest/download/Unvaled.zip always gives the newest
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$stream = [IO.File]::Open($zip, 'Create')
$archive = New-Object IO.Compression.ZipArchive($stream, 'Create')
try {
    foreach ($f in $files) {
        $name = if ($f -like 'docs\*') { 'docs/' + (Split-Path $f -Leaf) } elseif ($f -like '*THIRD-PARTY.txt') { 'lib/THIRD-PARTY.txt' } else { Split-Path $f -Leaf }
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, "$root\$f", "BepInEx/plugins/Unvaled/$name") | Out-Null
    }
    foreach ($f in 'winhttp.dll', 'doorstop_config.ini', '.doorstop_version') {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, "$game\$f", $f) | Out-Null
    }
    foreach ($f in Get-ChildItem "$game\BepInEx\core" -Filter *.dll) {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $f.FullName, "BepInEx/core/$($f.Name)") | Out-Null
    }
}
finally { $archive.Dispose(); $stream.Dispose() }
Write-Host "Written: $zip"
