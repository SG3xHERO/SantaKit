# Signs files with a certificate kept in a .pfx file. GitHub uses it when the SIGN_PFX secret is set.
#   $env:SIGN_PFX             the .pfx file as base64
#   $env:SIGN_PFX_PASSWORD    its password
param([Parameter(Mandatory)][string[]]$Files)
$ErrorActionPreference = 'Stop'
$tool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" | Sort-Object FullName | Select-Object -Last 1
if (!$tool) { throw 'signtool.exe is missing. It comes with the Windows SDK.' }
$pfx = [IO.Path]::GetTempFileName()
try {
  [IO.File]::WriteAllBytes($pfx, [Convert]::FromBase64String($env:SIGN_PFX))
  & $tool.FullName sign /fd SHA256 /td SHA256 /tr http://timestamp.digicert.com /f $pfx /p $env:SIGN_PFX_PASSWORD /d SantaKit $Files
  if ($LASTEXITCODE) { throw 'Signing failed' }
}
finally { Remove-Item $pfx }
