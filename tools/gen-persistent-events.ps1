<#
.SYNOPSIS
  Regenerates tests/Unvaled.Core.Tests/Data/persistent-events.txt (and arena-events.txt) from a banks.txt dump.

.DESCRIPTION
  banks.txt is the research dump of every Wwise SoundBank ("## BANK <name> lang=... events=N"
  followed by "  E <event>" lines). Only the banks the game keeps loaded in every scene
  (SceneController._persistantSoundBanks) are kept, so the list is exactly what the mod may post anywhere.
  arena-events.txt lists each arena's own scene bank ("<bank> <event>" per line): SceneController loads the bank
  named after the level, so those events are playable only inside that arena (the scene linter uses it).

.EXAMPLE
  ./tools/gen-persistent-events.ps1 -BanksTxt path/to/banks.txt
#>
param(
    [Parameter(Mandatory = $true)][string]$BanksTxt,
    [string]$Out,
    [string]$ArenaOut
)

$ErrorActionPreference = 'Stop'
# Windows PowerShell 5.1 leaves $PSScriptRoot empty inside param() defaults.
if (-not $Out) { $Out = Join-Path $PSScriptRoot '..\tests\Unvaled.Core.Tests\Data\persistent-events.txt' }
if (-not $ArenaOut) { $ArenaOut = Join-Path $PSScriptRoot '..\tests\Unvaled.Core.Tests\Data\arena-events.txt' }

$persistent = @('ATMOSPHERE', 'COMBAT', 'THEME', 'TRANSITION', 'Transitions', 'Enviro_SFX',
                'GamePlay_SFX', 'Menu_SFX', 'GamePlay_VO', 'Interactions_VO', 'Menu_VO')

# The arena scenes of Core/Content/Arenas.cs; each loads the bank of the same name.
$arenas = @('Player_Equipment_DEMO', 'CH02_06a_combat_wolves', 'CH06_03_combat_stores', 'CH03_10_combat_clansman', 'Open_Combat_DEMO', 'CH07_04_prize')
$arenaLines = New-Object 'System.Collections.Generic.List[string]'
$bank = $null

$events = New-Object 'System.Collections.Generic.SortedSet[string]' ([StringComparer]::Ordinal)
$seen = New-Object 'System.Collections.Generic.HashSet[string]'
$keep = $false
foreach ($line in [IO.File]::ReadAllLines((Resolve-Path $BanksTxt))) {
    if ($line -match '^## BANK (\S+)') {
        # -ccontains: bank names are case-sensitive (TRANSITION and Transitions are different banks).
        $bank = $Matches[1]
        $keep = $persistent -ccontains $bank
        if ($keep) { [void]$seen.Add($bank) }
    } elseif ($line -match '^\s+E (\S+)') {
        if ($keep) { [void]$events.Add($Matches[1]) }
        if ($arenas -ccontains $bank) { $arenaLines.Add("$bank $($Matches[1])") }
    }
}

$missing = $persistent | Where-Object { -not $seen.Contains($_) }
if ($missing) { throw "banks.txt has no section for persistent bank(s): $($missing -join ', ')" }

$outPath = [IO.Path]::GetFullPath($Out)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($outPath)) | Out-Null
# LF endings, no BOM: the file is checked in and diffed.
[IO.File]::WriteAllText($outPath, (($events -join "`n") + "`n"), (New-Object Text.UTF8Encoding($false)))
Write-Host "$($events.Count) events from $($seen.Count) persistent banks -> $outPath"

$arenaPath = [IO.Path]::GetFullPath($ArenaOut)
[IO.File]::WriteAllText($arenaPath, (($arenaLines -join "`n") + "`n"), (New-Object Text.UTF8Encoding($false)))
Write-Host "$($arenaLines.Count) arena-bank events -> $arenaPath"
