# On GitHub: downloads the reference files that "santa refs" made, from their private place.
$ErrorActionPreference = 'Stop'
if (!$env:REFS_URL) { throw 'Set the REFS_URL and REFS_TOKEN secrets, see docs/releasing.md' }
$zip = "$env:RUNNER_TEMP\refs.zip"
Invoke-WebRequest $env:REFS_URL -Headers @{ Authorization = "token $env:REFS_TOKEN" } -OutFile $zip -UseBasicParsing
Expand-Archive $zip "$env:RUNNER_TEMP\refs" -Force
"SANTAKIT_REFS=$env:RUNNER_TEMP\refs" >> $env:GITHUB_ENV
$env:SANTAKIT_REFS = "$env:RUNNER_TEMP\refs"
