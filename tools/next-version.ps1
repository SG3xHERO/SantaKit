# Used by the release workflow. Works out the number of the next release, and with -Write puts it into the files.
# The Version in Kit.cs is released as it is the first time. After that every push with changes counts up: 1.0.0, 1.0.1, 1.0.2.
# A mod that changed counts up the same way, so that the website and the app see that it is newer.
# Prints nothing when there is nothing new to release.
param([switch]$Write)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$shipped = 'src', 'mods', 'app', 'studio', 'tools', 'vendor', 'licenses', 'THIRD-PARTY.md'

function Invoke-Git {
  $out = & git -C $root @args
  if ($LASTEXITCODE) { throw "git $args failed" }
  $out
}
function Add-Patch($Version, $Count) {
  $v = [Version]$Version
  "$($v.Major).$($v.Minor).$($v.Build + $Count)"
}
function Set-Version($File, $Pattern, $Version) {
  $text = [IO.File]::ReadAllText($File)
  [IO.File]::WriteAllText($File, ([regex]$Pattern).Replace($text, "`${1}$Version`${2}", 1))
}

if ((Invoke-Git rev-parse --is-shallow-repository) -eq 'true') { throw 'This needs the whole history: use fetch-depth: 0' }
$kit = "$root\src\SantaKit\Kit.cs"
$next = $base = [regex]::Match([IO.File]::ReadAllText($kit), 'Version = "(\d+\.\d+\.\d+)"').Groups[1].Value
if (!$base) { throw 'No version in Kit.cs' }
if (Invoke-Git tag --list "v$base") {
  $next = Add-Patch $base ([int](Invoke-Git rev-list --count "v$base..HEAD" '--' @shipped))
  if (Invoke-Git tag --list "v$next") { return }
}
if ($Write) {
  Set-Version $kit '(Version = ")[^"]+(")' $next
  foreach ($file in Get-ChildItem "$root\mods\*\mod.json") {
    $folder = "mods/$($file.Directory.Name)"
    $set = Invoke-Git log -1 --format=%H '-Gversion. *:' '--' "$folder/mod.json"
    if (!$set) { continue }
    $count = [int](Invoke-Git rev-list --count "$set..HEAD" '--' $folder)
    if (!$count) { continue }
    $pattern = '("version"\s*:\s*")(?:[^"]+)(")'
    $old = [regex]::Match([IO.File]::ReadAllText($file.FullName), '"version"\s*:\s*"([^"]+)"').Groups[1].Value
    Set-Version $file.FullName $pattern (Add-Patch $old $count)
  }
}
$next
