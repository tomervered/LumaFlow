param([int]$Port)
. (Join-Path $PSScriptRoot 'tools/Installer.Common.ps1')
if (-not $Port) { $Port = Get-LumaFlowPort }
Stop-LumaFlow $Port
