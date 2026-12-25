# Makes the outline of the game's code: every name, no instructions. Used by santa.ps1.
# It is enough to compile against and cannot run. It still comes from the game, so keep it in a private place, never in this repository.

function New-References {
  $managed = "$(Find-Game)\Long Live Santa_Data\Managed"
  $core = "$(Get-BepInEx)\BepInEx\core"
  Add-Type -Path "$core\Mono.Cecil.dll"
  $stage = "$Build\refs"
  if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
  New-Item -ItemType Directory -Force $stage | Out-Null

  $resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
  $resolver.AddSearchDirectory($managed)
  $settings = New-Object Mono.Cecil.ReaderParameters
  $settings.AssemblyResolver = $resolver
  foreach ($name in $GameFiles) {
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$managed\$name.dll", $settings)
    foreach ($type in $assembly.MainModule.GetTypes()) {
      foreach ($method in $type.Methods) {
        if (!$method.HasBody) { continue }
        $body = New-Object Mono.Cecil.Cil.MethodBody $method
        $worker = $body.GetILProcessor()
        $worker.Append($worker.Create([Mono.Cecil.Cil.OpCodes]::Ldnull))
        $worker.Append($worker.Create([Mono.Cecil.Cil.OpCodes]::Throw))
        $method.Body = $body
      }
    }
    $assembly.MainModule.Resources.Clear()
    $assembly.Write("$stage\$name.dll")
    $assembly.Dispose()
  }
  New-Zip $stage "$Build\santakit-refs.zip"
  Say "Made $Build\santakit-refs.zip" Green
}
