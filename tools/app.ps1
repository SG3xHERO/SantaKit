# Compiles the SantaKit app for Windows. Used by santa.ps1. It needs neither the game nor Visual Studio.

function Get-Version { [regex]::Match((Get-Content "$Root\src\SantaKit\Kit.cs" -Raw), 'Version = "([^"]+)"').Groups[1].Value }

function Get-StudioFiles { Get-ChildItem "$Root\studio" -File | Where-Object { $_.Name -ne 'examples.json' } }

# The Studio and the pictures go inside the exe, so the app is one file.
function Invoke-AppCompiler($Sources, $Output, $More) {
  $version = Get-Version
  $info = "$Build\AppInfo.cs"
  New-Item -ItemType Directory -Force $Build | Out-Null
  Set-Content $info -Encoding UTF8 @"
using System.Reflection;
[assembly: AssemblyTitle("SantaKit")]
[assembly: AssemblyProduct("SantaKit")]
[assembly: AssemblyDescription("Mods for Long Live Santa!")]
[assembly: AssemblyCopyright("SantaKit contributors, MIT license")]
[assembly: AssemblyVersion("$version.0")]
[assembly: AssemblyFileVersion("$version.0")]
[assembly: AssemblyInformationalVersion("$version")]
"@
  $compiler = Find-Compiler
  $wpf = "$(Split-Path $compiler)\WPF"
  $arguments = [IO.Path]::GetTempFileName()
  @('/nologo', '/optimize+', '/platform:anycpu', '/warn:3', "/out:`"$Output`"", "/win32icon:`"$Root\app\icon.ico`"", "/win32manifest:`"$Root\app\app.manifest`"") + $More +
    ('WindowsBase', 'PresentationCore', 'PresentationFramework' | ForEach-Object { "/r:`"$wpf\$_.dll`"" }) +
    ('System.Xaml', 'System.Net.Http', 'System.IO.Compression', 'System.Web.Extensions', 'Microsoft.CSharp' | ForEach-Object { "/r:$_.dll" }) +
    ('Window.xaml', 'icon.ico', 'home.jpg' | ForEach-Object { "/res:`"$Root\app\$_`",$_" }) +
    (Get-StudioFiles | ForEach-Object { "/res:`"$($_.FullName)`",studio/$($_.Name)" }) +
    ($Sources + $info | ForEach-Object { "`"$_`"" }) | Set-Content $arguments -Encoding UTF8
  $text = & $compiler "@$arguments"
  $failed = $LASTEXITCODE
  Remove-Item $arguments
  foreach ($line in $text) { Say $line $(if ($line -match ': error') { 'Red' } else { 'Yellow' }) }
  if ($failed) { Stop-With "Could not build $(Split-Path $Output -Leaf)" }
}

function Build-App {
  Update-Studio
  New-Item -ItemType Directory -Force "$Root\dist" | Out-Null
  Invoke-AppCompiler (Get-ChildItem "$Root\app\*.cs").FullName "$Root\dist\SantaKit-Setup.exe" @('/target:winexe')
  $stage = "$Build\studio"
  if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
  New-Item -ItemType Directory -Force $stage | Out-Null
  Get-StudioFiles | Copy-Item -Destination $stage
  [IO.File]::WriteAllText("$stage\version.txt", (Get-Version))
  New-Zip $stage "$Root\dist\SantaKit-Studio.zip"
  Say "Made SantaKit-Setup.exe and SantaKit-Studio.zip in $Root\dist" Green
}

function Test-App($Pictures) {
  Update-Studio
  $sources = (Get-ChildItem "$Root\app\*.cs").FullName + "$Root\app\tests\Tests.cs"
  Invoke-AppCompiler $sources "$Build\app-tests.exe" @('/target:exe', '/main:SantaKitApp.Tests')
  & "$Build\app-tests.exe" $Pictures | Out-Host
  if ($LASTEXITCODE) { Stop-With 'The app has a problem' }
}
