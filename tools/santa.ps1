<#
.SYNOPSIS
  Make, build, test and share mods for Long Live Santa.
.DESCRIPTION
  santa new <id> -Kind <kind>     start a mod from a template
                                  kinds: weapon, map, mode, rules, cosmetic, emote, music, code
  santa build [id ...]            compile SantaKit and every mod, or only the ones you name
  santa check [id ...]            build, start the game, and report mods that do not load
  santa run <id ...>              play a short script and take screenshots
      -Map <id>                   on this map
      -Steps "..."                what to do, see docs/testing.md
      -ClientSteps "..."          the same for a second player, who joins and downloads the mods
  santa studio                    open SantaKit Studio, the 3D editor, in your browser
  santa pack <id>                 make a zip of one mod to share
  santa install [id ...]          put SantaKit and the mods into your game
  santa app                       make SantaKit-Setup.exe, the Windows app
  santa test                      test the app on a made-up game folder
      -Out <folder>               and save pictures of its window
  santa release                   make everything that goes on the GitHub release
  santa refs                      make the reference files that GitHub needs to compile C# mods

  Needs Windows and the game, nothing else. If the game is not found, use -Game or set LLS_GAME.
#>
param(
  [Parameter(Position = 0)][string]$Command = 'help',
  [Parameter(Position = 1, ValueFromRemainingArguments = $true)][string[]]$Ids,
  [string]$Kind = 'code',
  [string]$Map = '',
  [string]$Steps = 'wait 1;shot',
  [string]$ClientSteps = '',
  [string]$Game = '',
  [string]$Out = '',
  [int]$Timeout = 100,
  [int]$Width = 1280,
  [int]$Height = 720,
  [switch]$Json
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

$Root = Split-Path $PSScriptRoot
$Build = "$Root\build"
$ModsDir = "$Root\mods"
$KitDll = "$Build\SantaKit.dll"
$Ids = @($Ids | ForEach-Object { $_ -split ',' } | Where-Object { $_ })

function Say($Text, $Color = 'Gray') { Write-Host $Text -ForegroundColor $Color }
function Stop-With($Text) { Say $Text Red; exit 1 }

. "$PSScriptRoot\build.ps1"
. "$PSScriptRoot\game.ps1"
. "$PSScriptRoot\studio.ps1"
. "$PSScriptRoot\app.ps1"
. "$PSScriptRoot\refs.ps1"

function New-Mod($Id) {
  if ($Id -cnotmatch '^[a-z0-9]+(-[a-z0-9]+)*$') {
    Stop-With 'Use lower-case words joined by dashes, for example: santa new candy-cannon -Kind weapon'
  }
  $from = "$Root\templates\$Kind"
  $to = "$ModsDir\$Id"
  if (!(Test-Path $from)) { Stop-With "-Kind should be one of: $((Get-ChildItem "$Root\templates" -Directory).Name -join ', ')" }
  if (Test-Path $to) { Stop-With "$to already exists" }

  $name = (Get-Culture).TextInfo.ToTitleCase($Id.Replace('-', ' '))
  $class = $name.Replace(' ', '')
  if ($class -match '^\d') { $class = "Mod$class" }
  Copy-Item $from $to -Recurse
  foreach ($file in Get-ChildItem $to -Recurse -File) {
    if ('.json', '.cs', '.md', '.txt', '.csproj' -contains $file.Extension) {
      $text = [IO.File]::ReadAllText($file.FullName).Replace('__id__', $Id).Replace('__name__', $name).Replace('__class__', $class)
      [IO.File]::WriteAllText($file.FullName, $text)
    }
    if ($file.Name -match '__') { Rename-Item $file.FullName $file.Name.Replace('__id__', $Id).Replace('__class__', $class) }
  }
  Say "Made $to" Green
  Say "Next: santa check $Id"
}

function New-Release {
  $version = Get-Version
  $stage = "$Build\release"
  if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
  New-Item -ItemType Directory -Force "$stage\BepInEx\plugins" | Out-Null
  Copy-Item "$(Get-BepInEx)\*" $stage -Recurse -Force
  Copy-Item $KitDll "$stage\BepInEx\plugins"
  Remove-Item "$stage\changelog.txt" # BepInEx's, not ours
  New-Item -ItemType Directory -Force "$stage\BepInEx\licenses" | Out-Null
  Copy-Item "$Root\licenses\*", "$Root\THIRD-PARTY.md" "$stage\BepInEx\licenses"
  Copy-Item "$Root\tools\install.txt" "$stage\SantaKit - how to install.txt"
  foreach ($id in Get-AllMods) { Copy-Mod $id "$stage\Mods" }
  # The app reads these two to know what is installed, also when somebody unpacked the zip by hand.
  New-Item -ItemType Directory -Force "$stage\BepInEx\SantaKit" | Out-Null
  [IO.File]::WriteAllText("$stage\BepInEx\SantaKit\version.txt", $version)
  $names = @(Get-ChildItem $stage -Recurse -File -Force | ForEach-Object { $_.FullName.Substring($stage.Length + 1).Replace('\', '/') }) + 'BepInEx/SantaKit/installed.txt'
  [IO.File]::WriteAllText("$stage\BepInEx\SantaKit\installed.txt", ($names -join "`r`n"))
  $zip = "$Root\dist\SantaKit-$version.zip"
  New-Zip $stage $zip
  Say "Made $zip" Green
}

$all = if ($Ids.Count) { $Ids } else { Get-AllMods }
switch ($Command) {
  'new' {
    if ($Ids.Count -ne 1) { Stop-With 'Give the mod one name, for example: santa new candy-cannon -Kind weapon' }
    New-Mod $Ids[0]
  }
  'build' {
    Build-All $all
    Say 'Everything is built' Green
  }
  'check' {
    Build-All $all
    Start-Script $all '' 'menu-only;wait 0.5'
  }
  'run' {
    if (!$Ids.Count) { Stop-With 'Which mods? For example: santa run skateboard -Steps "give skateboard;run 2;shot"' }
    Build-All $Ids
    Start-Script $Ids $Map $Steps
  }
  'studio' {
    Update-Studio
    Start-Process "$Root\studio\index.html"
  }
  'pack' {
    if ($Ids.Count -ne 1) { Stop-With 'Which mod?' }
    Build-All $Ids
    $mod = Read-Mod $Ids[0]
    $stage = "$Build\pack"
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    Copy-Mod $Ids[0] $stage
    $zip = "$Root\dist\$($mod.Info.id)-$($mod.Info.version).zip"
    New-Zip $stage $zip
    Say "Made $zip" Green
    Say "Players unpack it into the game's Mods folder."
  }
  'install' {
    Build-All $all
    $folder = Find-Game
    Install-Kit $folder
    foreach ($id in $all) { Copy-Mod $id "$folder\Mods" }
    Say "Installed $(@($all).Count) mods in $folder" Green
  }
  'release' {
    Build-All (Get-AllMods)
    New-Release
    Build-App
  }
  'app' { Build-App }
  'test' { Test-App $Out }
  'refs' { New-References }
  default { Get-Help $PSCommandPath | Out-String | Write-Host }
}
