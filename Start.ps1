param([int]$Port)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools/Installer.Common.ps1')
if (-not $Port) { $Port = Get-LumaFlowPort }
try { if ((Invoke-RestMethod "http://127.0.0.1:$Port/health" -TimeoutSec 2).app -eq 'LumaFlow') { Invoke-RestMethod "http://127.0.0.1:$Port/api/desktop/show" -Method Post -Headers @{Authorization=("Bearer "+(Invoke-RestMethod "http://127.0.0.1:$Port/api/bootstrap").token)} | Out-Null; exit } } catch {}
$installed = Join-Path $env:ProgramFiles 'LumaFlow/LumaFlow.exe'
if (Test-Path -LiteralPath $installed) { Start-ScheduledTask -TaskName 'LumaFlow' } else { Start-Process -FilePath (Join-Path $PSScriptRoot 'app/LumaFlow.exe') -ArgumentList "--port $Port" -WindowStyle Hidden }
$package = Get-LumaFlowPackage (Join-Path $PSScriptRoot 'app')
Wait-LumaFlow $Port $package.version
Invoke-RestMethod "http://127.0.0.1:$Port/api/desktop/show" -Method Post -Headers @{Authorization=("Bearer "+(Invoke-RestMethod "http://127.0.0.1:$Port/api/bootstrap").token)} | Out-Null
