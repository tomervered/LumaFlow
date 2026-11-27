$ErrorActionPreference='Stop'
if(-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Approve the Windows administrator prompt to update Program Files.'}
$source=Join-Path $PSScriptRoot 'classic-interface'
$target=Join-Path $env:ProgramFiles 'LumaFlow/wwwroot'
$files=@('index.html','ui.js','ui.css','icon.svg','manifest.json','theme-init.js')
if((Invoke-RestMethod 'http://localhost:5278/health' -TimeoutSec 3).version -ne '1.3.3'){throw 'This interface build targets LumaFlow 1.3.3. Rebuild for the installed version first.'}
foreach($file in $files){if(-not(Test-Path -LiteralPath (Join-Path $source $file))){throw "Missing interface file: $file"}}
$baseline=Join-Path $PSScriptRoot 'recovery/installed-1.3.3/wwwroot/ui.js'
if(-not [IO.File]::ReadAllText((Join-Path $source 'ui.js')).StartsWith([IO.File]::ReadAllText($baseline),[StringComparison]::Ordinal)){throw 'Theme interface must retain the original hardware control script.'}
$backup=Join-Path $env:ProgramFiles ('LumaFlow/pre-classic-'+(Get-Date -Format yyyyMMdd-HHmmss))
Copy-Item -LiteralPath $target -Destination $backup -Recurse
foreach($file in $files){Copy-Item -LiteralPath (Join-Path $source $file) -Destination (Join-Path $target $file) -Force}
foreach($file in $files){if((Get-FileHash -LiteralPath (Join-Path $source $file)).Hash -ne (Get-FileHash -LiteralPath (Join-Path $target $file)).Hash){throw "Installed file did not match: $file"}}
'Theme selector installed. Original hardware control script, engine, device settings, startup and firewall unchanged.'|Set-Content -LiteralPath (Join-Path $PSScriptRoot 'classic-install-result.txt')
