# Installing into a game, and running test scripts in it. Used by santa.ps1.

function Install-Kit($Folder) {
  if (!(Test-Path "$Folder\BepInEx\core\BepInEx.dll")) {
    Copy-Item "$(Get-BepInEx)\*" $Folder -Recurse -Force
    Say 'Installed BepInEx'
  }
  New-Item -ItemType Directory -Force "$Folder\BepInEx\plugins", "$Folder\BepInEx\SantaKit", "$Folder\Mods" | Out-Null
  $target = "$Folder\BepInEx\plugins\SantaKit.dll"
  if ((Test-Path $target) -and (Get-FileHash $target).Hash -eq (Get-FileHash $KitDll).Hash) { return }
  try { Copy-Item $KitDll $target -Force } catch { Stop-With 'Close the game first.' }
}

# SantaKit reads launch.txt once when the game starts, and does what it says.
function Start-TestGame($Folder, $Out, $Request) {
  if (!('QuietWindow' -as [type])) {
    Add-Type -Path "$PSScriptRoot\QuietWindow.cs" -ReferencedAssemblies System.Windows.Forms, System.Drawing
  }
  New-Item -ItemType Directory -Force $Out | Out-Null
  $file = "$Folder\BepInEx\SantaKit\launch.txt"
  [IO.File]::WriteAllLines($file, @('action=dev', "time=$([DateTime]::UtcNow.Ticks)", "out=$Out") + $Request)

  # Without these the game closes, and Steam starts it again without the script.
  $env:SteamAppId = '763410'
  $env:SteamGameId = '763410'
  $company = Get-Content "$Folder\Long Live Santa_Data\app.info" -TotalCount 1
  $slot = if ($Out -like '*\client') { 1 } else { 0 }
  $arguments = "-screen-width $Width -screen-height $Height -screen-fullscreen 0 -logFile `"$Out\unity.log`""
  $process = [QuietWindow]::Start("$Folder\Long Live Santa.exe", $arguments, $Folder, $slot, $company)

  # A second player starts from the same folder, so wait until this one has read its file.
  $end = (Get-Date).AddSeconds(20)
  while ((Test-Path $file) -and !$process.HasExited -and (Get-Date) -lt $end) { Start-Sleep -Milliseconds 100 }
  return $process
}

function Show-Report($File) {
  $text = Get-Content $File -Raw -Encoding UTF8
  $report = $text | ConvertFrom-Json
  if ($Json) {
    Write-Host $text
    return [bool]$report.ok
  }
  foreach ($line in $report.notes) { Say "  $line" }
  foreach ($line in $report.warnings) { Say "  warning: $line" Yellow }
  foreach ($line in $report.errors) { Say "  error: $line" Red }
  foreach ($line in $report.screenshots) { Say "  $line" Cyan }
  Say "  report: $File"
  return [bool]$report.ok
}

function Start-Script($Ids, $Map, $Steps) {
  $folder = Find-Game
  Install-Kit $folder
  if (!$Out) { $Out = "$Build\runs\$(Get-Date -Format yyyyMMdd-HHmmss)" }
  New-Item -ItemType Directory -Force $Out | Out-Null
  $Out = (Resolve-Path $Out).Path
  foreach ($old in 'report.json', 'code.txt', 'client\report.json') {
    if (Test-Path "$Out\$old") { Remove-Item "$Out\$old" }
  }

  $mods = @($Ids | ForEach-Object { Read-Mod $_ })
  $folders = @($mods | ForEach-Object { Split-Path $_.Dir }) + $ModsDir | Select-Object -Unique
  $request = @("mods=$($mods.Info.id -join ',')", "map=$Map", "steps=$Steps", "folder=$($folders -join '|')")
  $twoPlayers = $ClientSteps -ne ''
  if ($twoPlayers) { $request += "codefile=$Out\code.txt", "waitfor=$Out\client\report.json", 'role=host' }

  $games = @(Start-TestGame $folder $Out $request)
  $reports = @("$Out\report.json")
  if ($twoPlayers) {
    # The second player has none of the mods and gets them from the first, like a friend would.
    $games += Start-TestGame $folder "$Out\client" @('mods=', 'fresh=1', "steps=$ClientSteps", "codefile=$Out\code.txt", 'waitfor=', 'role=client')
    $reports += "$Out\client\report.json"
  }

  $end = (Get-Date).AddSeconds($Timeout)
  while (@($reports | Where-Object { !(Test-Path $_) }).Count -and (Get-Date) -lt $end) {
    Start-Sleep -Milliseconds 250
    if (!@($games | Where-Object { !$_.HasExited }).Count) { break }
  }
  Start-Sleep -Milliseconds 500

  $ok = $true
  foreach ($report in $reports) {
    if ($twoPlayers) { Say $(if ($report -like '*\client\*') { 'Second player:' } else { 'Host:' }) White }
    if (Test-Path $report) {
      if (!(Show-Report $report)) { $ok = $false }
    }
    else {
      $ok = $false
      Say "  The game did not finish. See $(Split-Path $report)\unity.log and $folder\BepInEx\LogOutput.log" Red
    }
  }
  foreach ($process in $games) {
    if (!$process.WaitForExit(8000)) { Stop-Process -Id $process.Id }
  }
  if (!$ok) { Stop-With 'There are problems.' }
  Say 'OK' Green
}
