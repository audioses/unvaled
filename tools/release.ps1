<#
  Publishes a release: tools/release.ps1 1.1.0
  Sets the version, builds, tests, packs, commits, pushes and creates the GitHub release with the zip. The notes list the
  commits since the last release. Run it on main with everything committed. If a step fails, fix it and run it again.
#>
param([Parameter(Mandatory = $true)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$tag = "v$Version"
$versionFiles = 'Directory.Build.props', 'src/Unvaled/Plugin.cs'
function Invoke-Checked([scriptblock]$Command) {
    $out = & $Command
    if ($LASTEXITCODE) { throw "failed: $Command" }
    $out
}

Push-Location $root
try {
    if ((Invoke-Checked { git branch --show-current }) -ne 'main') { throw 'switch to main first' }
    if (Invoke-Checked { git status --porcelain }) { throw 'commit your changes first' }
    Invoke-Checked { git fetch --quiet --tags origin }
    if ([int](Invoke-Checked { git rev-list --count HEAD..origin/main })) { throw 'GitHub has newer commits: pull first' }
    if (Invoke-Checked { git tag --list $tag }) { throw "$tag is already released" }

    try {
        foreach ($f in $versionFiles) {
            $text = [IO.File]::ReadAllText("$root\$f")
            $text = $text -replace '(?<=<Version>)[\d.]+(?=</Version>)', $Version -replace '(?<= Version = ")[\d.]+(?=")', $Version
            [IO.File]::WriteAllText("$root\$f", $text, (New-Object Text.UTF8Encoding $false))
        }
        & "$PSScriptRoot\pack.ps1"
    }
    catch {
        git checkout --quiet -- $versionFiles
        throw
    }

    $last = git tag --list 'v*' --merged HEAD --sort=-v:refname | Select-Object -First 1
    $range = if ($last) { "$last..HEAD" } else { 'HEAD' }
    $changes = Invoke-Checked { git log $range --no-merges --invert-grep --grep='^Release [0-9]' --format='- %s' }
    $notes = "$root\dist\notes-$Version.md"
    $body = @("Changes:", "") + $changes + @("", "**To update,** close the game and copy the files in the zip over the old ones in the game folder. [How to install](https://github.com/audioses/unvaled#installation).")
    [IO.File]::WriteAllLines($notes, [string[]]$body)

    if (Invoke-Checked { git status --porcelain }) { Invoke-Checked { git commit --quiet -m "Release $Version" -- $versionFiles } }
    Invoke-Checked { git push --quiet origin main }
    $commit = Invoke-Checked { git rev-parse HEAD }
    Invoke-Checked { gh release create $tag "$root\dist\Unvaled-$Version.zip" --repo audioses/unvaled --target $commit --title "Unvaled $Version" --notes-file $notes }
}
finally { Pop-Location }
