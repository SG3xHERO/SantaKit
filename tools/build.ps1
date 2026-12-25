# Finding the game, compiling, and packing. Used by santa.ps1.

function Find-Game {
  $exe = 'Long Live Santa.exe'
  foreach ($path in $Game, $env:LLS_GAME) {
    if (!$path) { continue }
    if (Test-Path "$path\$exe") { return (Resolve-Path $path).Path }
    Stop-With "The game is not in $path"
  }

  # Steam lists every library folder in one file.
  $libraries = @()
  $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
  if ($steam) {
    $libraries += $steam
    $list = "$steam\steamapps\libraryfolders.vdf"
    if (Test-Path $list) {
      foreach ($match in [regex]::Matches((Get-Content $list -Raw), '"path"\s+"([^"]+)"')) {
        $libraries += $match.Groups[1].Value.Replace('\\', '\')
      }
    }
  }
  foreach ($library in $libraries) {
    $path = "$library\steamapps\common\Long Live Santa"
    if (Test-Path "$path\$exe") { return (Resolve-Path $path).Path }
  }
  Stop-With 'Could not find Long Live Santa. Pass -Game "C:\path\to\Long Live Santa".'
}

function Find-Compiler {
  foreach ($folder in 'Framework64', 'Framework') {
    $path = "$env:WINDIR\Microsoft.NET\$folder\v4.0.30319\csc.exe"
    if (Test-Path $path) { return $path }
  }
  Stop-With 'The C# compiler that comes with Windows is missing (.NET Framework 4).'
}

# Unpacks BepInEx once and returns the folder.
function Get-BepInEx {
  $folder = "$Build\bepinex"
  if (!(Test-Path "$folder\BepInEx\core\BepInEx.dll")) {
    New-Item -ItemType Directory -Force $folder | Out-Null
    $zip = Get-Item "$Root\vendor\BepInEx*.zip" | Select-Object -First 1
    [IO.Compression.ZipFile]::ExtractToDirectory($zip.FullName, $folder)
  }
  return $folder
}

# The game's own files that code can use.
$GameFiles = 'mscorlib', 'System', 'System.Core', 'System.Xml', 'UnityEngine', 'UnityEngine.UI', 'Assembly-CSharp', 'Assembly-CSharp-firstpass',
  'bolt', 'bolt.user', 'udpkit', 'udpkit.common', 'udpkit.platform.dotnet', 'udpkit.platform.photon', 'Photon3Unity3D'

# The game runs on .NET 3.5, and the compiler in Windows knows C# 5.
function Invoke-Compiler($Sources, $Output, $Extra) {
  # GitHub's computers do not have the game. They get its outline from "santa refs".
  $managed = if ($env:SANTAKIT_REFS) { $env:SANTAKIT_REFS } else { "$(Find-Game)\Long Live Santa_Data\Managed" }
  $core = "$(Get-BepInEx)\BepInEx\core"
  $references = @($GameFiles | ForEach-Object { "$managed\$_.dll" }) + "$core\BepInEx.dll" + "$core\0Harmony.dll" + @($Extra | Where-Object { $_ })

  New-Item -ItemType Directory -Force (Split-Path $Output) | Out-Null
  $arguments = [IO.Path]::GetTempFileName()
  @('/nologo', '/nostdlib+', '/target:library', '/optimize+', '/warn:3', '/nowarn:1701,1702,0618', "/out:`"$Output`"") +
    ($references | ForEach-Object { "/r:`"$_`"" }) +
    ($Sources | ForEach-Object { "`"$_`"" }) | Set-Content $arguments -Encoding UTF8
  $text = & (Find-Compiler) /noconfig "@$arguments"
  $failed = $LASTEXITCODE
  Remove-Item $arguments

  foreach ($line in $text) { Say $line $(if ($line -match ': error') { 'Red' } else { 'Yellow' }) }
  if ($failed) { Stop-With "Could not build $(Split-Path $Output -Leaf)" }
}

function Get-Newest($Files) { ($Files | Sort-Object LastWriteTimeUtc -Descending)[0].LastWriteTimeUtc }

function Build-Kit {
  $sources = Get-ChildItem "$Root\src\SantaKit\*.cs"
  if ((Test-Path $KitDll) -and (Get-Item $KitDll).LastWriteTimeUtc -ge (Get-Newest $sources)) { return }
  Invoke-Compiler $sources.FullName $KitDll
  Say 'Built SantaKit' Green
}

function Read-Mod($Id) {
  $folder = if (Test-Path "$Id\mod.json") { (Resolve-Path $Id).Path } else { "$ModsDir\$Id" }
  if (!(Test-Path "$folder\mod.json")) { Stop-With "There is no mod in $folder" }
  try { $info = Get-Content "$folder\mod.json" -Raw -Encoding UTF8 | ConvertFrom-Json }
  catch { Stop-With "$folder\mod.json is not valid JSON: $($_.Exception.Message)" }
  $name = Split-Path $folder -Leaf
  if ($info.id -ne $name) { Stop-With "The folder is called $name but its mod.json says `"id`": `"$($info.id)`". They should be the same." }
  return [pscustomobject]@{ Dir = $folder; Info = $info }
}

function Build-Mod($Id) {
  $mod = Read-Mod $Id
  if (!$mod.Info.entry) { return } # made of JSON only
  if (!(Test-Path "$($mod.Dir)\src")) { Stop-With "$Id has an `"entry`" but no src folder" }
  $output = "$($mod.Dir)\$($mod.Info.entry)"
  $sources = @(Get-ChildItem "$($mod.Dir)\src" -Recurse -Filter *.cs)
  $extra = @($KitDll)
  foreach ($needed in $mod.Info.requires) {
    $other = Read-Mod $needed
    if ($other.Info.entry) {
      Build-Mod $needed
      $extra += "$($other.Dir)\$($other.Info.entry)"
    }
  }
  if ((Test-Path $output) -and (Get-Item $output).LastWriteTimeUtc -gt (Get-Newest ($sources + (Get-Item $KitDll)))) { return }
  Invoke-Compiler $sources.FullName $output $extra
  Say "Built $Id" Green
}

function Build-All($Ids) {
  if ($env:SANTAKIT_BUILT) { return } # already built, and signed since
  Build-Kit
  foreach ($id in $Ids) { Build-Mod $id }
}

function Get-AllMods { (Get-ChildItem $ModsDir -Directory | Where-Object { Test-Path "$($_.FullName)\mod.json" }).Name }

# Everything a player needs, without the source code.
function Copy-Mod($Id, $To) {
  $mod = Read-Mod $Id
  $target = "$To\$($mod.Info.id)"
  if (Test-Path $target) { Remove-Item $target -Recurse -Force }
  New-Item -ItemType Directory -Force $target | Out-Null
  Get-ChildItem $mod.Dir | Where-Object { $_.Name -ne 'src' -and !$_.Name.StartsWith('.') } | Copy-Item -Destination $target -Recurse
}

function New-Zip($Folder, $Zip) {
  if (Test-Path $Zip) { Remove-Item $Zip }
  New-Item -ItemType Directory -Force (Split-Path $Zip) | Out-Null
  $Folder = (Resolve-Path $Folder).Path
  $archive = [IO.Compression.ZipFile]::Open($Zip, 'Create')
  try {
    foreach ($file in Get-ChildItem $Folder -Recurse -File -Force) {
      $name = $file.FullName.Substring($Folder.Length + 1).Replace('\', '/') # Windows PowerShell would write backslashes
      [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $name)
    }
  }
  finally { $archive.Dispose() }
}
