# Puts the schemas, templates and example mods into studio/data.js. Used by santa.ps1.
# A page opened from disk is not allowed to read other files, so it gets them as one script.

function Update-Studio {
  $files = @(Get-ChildItem "$Root\schemas\*.json") + @(Get-ChildItem "$Root\templates" -Recurse -Filter '__id__.json') + @(Get-Item "$Root\studio\examples.json")
  foreach ($id in Get-AllMods) {
    foreach ($kind in 'weapons', 'maps') { $files += @(Get-ChildItem "$ModsDir\$id\$kind\*.json" -ErrorAction SilentlyContinue) }
  }
  $lines = foreach ($file in $files) {
    $name = $file.FullName.Substring($Root.Length + 1).Replace('\', '/')
    $text = [IO.File]::ReadAllText($file.FullName).Replace("`r", '')
    '  "' + $name + '": ' + (ConvertTo-Json $text -Compress)
  }
  $text = "'use strict';`n// Made by: santa studio. Do not edit.`nconst STUDIO_FILES = {`n" + ($lines -join ",`n") + "`n};`n"
  $target = "$Root\studio\data.js"
  if (!(Test-Path $target) -or [IO.File]::ReadAllText($target) -ne $text) {
    [IO.File]::WriteAllText($target, $text)
    Say 'Built the Studio' Green
  }
}
