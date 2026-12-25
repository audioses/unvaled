<# Builds, tests and writes dist/Unvaled-<version>.zip, to extract into the game folder. Never touches the installed mod. #>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup.Version
if (-not (Select-String -Path "$root\src\Unvaled\Plugin.cs" -SimpleMatch "Version = `"$version`"")) { throw "Plugin.cs and Directory.Build.props have different versions" }

dotnet build "$root\Unvaled.sln" -c Release -p:Deploy=false
if ($LASTEXITCODE) { throw 'build failed' }
dotnet test "$root\tests\Unvaled.Core.Tests" -c Release --no-build
if ($LASTEXITCODE) { throw 'tests failed' }

$files = @(
    'src\Unvaled\bin\Release\net472\Unvaled.dll', 'src\Unvaled\bin\Release\net472\Unvaled.Core.dll',
    'src\ValeSpeech\bin\Release\net472\ValeSpeech.exe',
    'lib\nvda\nvdaControllerClient.dll', 'lib\nvda\LICENSE-LGPL-2.1.txt', 'lib\nvda\SOURCE.txt',
    'README.md', 'CONTRIBUTING.md', 'docs\GUIDE.md')
if (Test-Path "$root\LICENSE") { $files += 'LICENSE' }
New-Item -ItemType Directory -Force "$root\dist" | Out-Null
$zip = "$root\dist\Unvaled-$version.zip"
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$stream = [IO.File]::Open($zip, 'Create')
$archive = New-Object IO.Compression.ZipArchive($stream, 'Create')
try {
    foreach ($f in $files) {
        $name = if ($f -like 'docs\*') { 'docs/' + (Split-Path $f -Leaf) } elseif ($f -like 'lib\*SOURCE.txt') { 'nvdaControllerClient-SOURCE.txt' } else { Split-Path $f -Leaf }
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, "$root\$f", "BepInEx/plugins/Unvaled/$name") | Out-Null
    }
}
finally { $archive.Dispose(); $stream.Dispose() }
Write-Host "Written: $zip"
