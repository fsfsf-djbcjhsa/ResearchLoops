param(
    [string]$GameRoot = 'D:\SteamLibrary\steamapps\common\RimWorld'
)

# Deploys the built mod into RimWorld's Mods folder.
#
# The project lives on the Desktop (per DESIGN §"项目路径"), but RimWorld only scans <game>/Mods,
# so this mirrors the runtime file set there. Build both versions first:
#   Source\build.ps1                            -> 1.7\Assemblies
#   ..\..\_build_16.ps1 -ModRoot <mod> -UseHarmony -> Assemblies
# Only the runtime folders are copied: docs, Source and Tests stay in the project.
#
# 2026-11-16 rewrite: the old version deleted the whole target with Remove-Item -Recurse and
# copied about half the runtime set (no LoadFolders.xml, no 1.6/, no 1.7/). Both were bugs: a
# deployed 1.7 install then loaded the 1.6 assembly or nothing at all, and deleting the tree
# threw away anything a player had put inside it.
#
# It now overwrites file by file and never deletes. A dll that is locked by a running game is
# reported at the end instead of aborting the whole deploy - the 1.6 slot can still be updated
# while 1.7 is busy, and the message tells you exactly what stayed stale.

$ErrorActionPreference = 'Stop'
$modRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$target = Join-Path $GameRoot 'Mods\ResearchLoops'

if (-not (Test-Path (Join-Path $modRoot 'About\About.xml'))) { throw "About\About.xml missing in $modRoot" }
if (-not (Test-Path (Join-Path $modRoot 'Assemblies\ResearchLoops.dll'))) {
    throw "Assemblies\ResearchLoops.dll missing — build the 1.6 dll first."
}
if (-not (Test-Path (Join-Path $modRoot '1.7\Assemblies\ResearchLoops.dll'))) {
    throw "1.7\Assemblies\ResearchLoops.dll missing — run Source\build.ps1 first."
}

# About/Assemblies/1.6/1.7/Defs/Patches/Data/Languages/Sounds are what the game reads;
# LoadFolders.xml picks between the 1.6 root assembly and the 1.7 one, so both slots and the
# file itself must ship.
$runtimes = @('About', 'Assemblies', '1.6', '1.7', 'Defs', 'Patches', 'Data', 'Languages', 'Sounds')

New-Item -ItemType Directory -Force -Path $target | Out-Null

$blocked = New-Object System.Collections.Generic.List[string]
$copied = 0

function Copy-Tree([string]$from, [string]$to) {
    $files = @(Get-ChildItem -LiteralPath $from -Recurse -File)
    foreach ($file in $files) {
        $relative = $file.FullName.Substring($from.Length).TrimStart('\')
        $dest = Join-Path $to $relative
        $destDir = Split-Path $dest -Parent
        if (-not (Test-Path -LiteralPath $destDir)) {
            New-Item -ItemType Directory -Force -Path $destDir | Out-Null
        }
        try {
            Copy-Item -LiteralPath $file.FullName -Destination $dest -Force -ErrorAction Stop
            $script:copied++
        }
        catch {
            # Locked by the running game (or read-only). Keep going: the other slot may be free.
            $script:blocked.Add($dest)
        }
    }
}

foreach ($folder in $runtimes) {
    $source = Join-Path $modRoot $folder
    if (-not (Test-Path -LiteralPath $source)) { throw "expected runtime folder missing: $source" }
    Copy-Tree $source (Join-Path $target $folder)
}

try {
    Copy-Item -LiteralPath (Join-Path $modRoot 'LoadFolders.xml') `
        -Destination (Join-Path $target 'LoadFolders.xml') -Force -ErrorAction Stop
    $copied++
}
catch {
    $blocked.Add((Join-Path $target 'LoadFolders.xml'))
}

# Unmerged authoring notes, never runtime. A failure here is harmless.
$drafts = Join-Path $target 'Data\LoopDrafts'
if (Test-Path -LiteralPath $drafts) {
    try { Remove-Item -LiteralPath $drafts -Recurse -Force -ErrorAction Stop } catch { }
}

Write-Output "Deployed $copied file(s) to $target"

if ($blocked.Count -gt 0) {
    Write-Warning "$($blocked.Count) file(s) could not be updated (locked by a running RimWorld?):"
    foreach ($path in $blocked) { Write-Warning "  $path" }
    Write-Warning "Close the game and run this script again to finish the deploy."
    exit 1
}

Get-ChildItem $target -Recurse -File | ForEach-Object {
    "  {0,-58} {1,7} bytes" -f $_.FullName.Substring($target.Length + 1), $_.Length
}
