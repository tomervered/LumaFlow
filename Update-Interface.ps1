$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools/Installer.Common.ps1')
Assert-LumaFlowAdministrator
$port = Get-LumaFlowPort
$target = Join-Path $env:ProgramFiles 'LumaFlow'
$source = Join-Path $PSScriptRoot 'app'
$package = Get-LumaFlowPackage $source
if ((Invoke-RestMethod "http://127.0.0.1:$port/health" -TimeoutSec 3).version -ne $package.version) { throw 'The interface and installed engine versions differ. Use UPDATE-APP.cmd.' }
if ((Get-FileHash -LiteralPath (Join-Path $target 'LumaFlow.exe')).Hash -ne (Get-FileHash -LiteralPath (Join-Path $source 'LumaFlow.exe')).Hash) { throw 'Engine hashes differ. Use UPDATE-APP.cmd to update the matching engine and interface together.' }
$files = @($package.files.path | Where-Object { $_ -like 'wwwroot/*' }) + 'package-manifest.json'
$backup = Join-Path $target ('interface-backup-' + (Get-Date -Format yyyyMMdd-HHmmss))
Copy-LumaFlowFiles $target $backup $files
try { Copy-LumaFlowFiles $source $target $files; Get-LumaFlowPackage $target | Out-Null }
catch { Copy-LumaFlowFiles $backup $target $files; throw }
"Interface $($package.version) installed without restarting hardware control." | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'interface-update-result.txt')
