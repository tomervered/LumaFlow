$ErrorActionPreference='Stop'
if(-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Approve the Windows administrator prompt to restore Program Files.'}
$source=Join-Path $PSScriptRoot 'recovery/installed-1.3.3/wwwroot'
$target=Join-Path $env:ProgramFiles 'LumaFlow/wwwroot'
$files=@('index.html','ui.js','ui.css','icon.svg','manifest.json')
foreach($file in $files){if(-not(Test-Path -LiteralPath (Join-Path $source $file))){throw "Missing recovery file: $file"}}
$hashes=Get-Content -LiteralPath (Join-Path (Split-Path $source) 'hashes.json') -Raw|ConvertFrom-Json
foreach($file in $files){$expected=$hashes|Where-Object File -eq ('wwwroot/'+$file);if(-not $expected -or (Get-FileHash -LiteralPath (Join-Path $source $file)).Hash -ne $expected.SHA256){throw "Recovery file did not match its original hash: $file"}}
$backup=Join-Path $env:ProgramFiles ('LumaFlow/classic-backup-'+(Get-Date -Format yyyyMMdd-HHmmss))
Copy-Item -LiteralPath $target -Destination $backup -Recurse
foreach($file in $files){Copy-Item -LiteralPath (Join-Path $source $file) -Destination (Join-Path $target $file) -Force}
'Previous dashboard restored. Reload the browser. Hardware engine and settings unchanged.'|Set-Content -LiteralPath (Join-Path $PSScriptRoot 'restore-result.txt')
