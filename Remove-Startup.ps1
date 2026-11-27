. (Join-Path $PSScriptRoot 'tools/Installer.Common.ps1')
Assert-LumaFlowAdministrator
Stop-LumaFlow (Get-LumaFlowPort)
Get-ScheduledTask -TaskName 'LumaFlow' -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false
Get-NetFirewallRule -Name 'LumaFlow-Web','LumaFlow-Discovery' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
