param([switch]$RemoveSettings)
. (Join-Path $PSScriptRoot 'tools/Installer.Common.ps1')
Assert-LumaFlowAdministrator
Stop-LumaFlow (Get-LumaFlowPort)
Get-ScheduledTask -TaskName 'LumaFlow' -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false
Get-NetFirewallRule -Name 'LumaFlow-Web','LumaFlow-Discovery' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
$root = [IO.Path]::GetFullPath((Join-Path $env:ProgramFiles 'LumaFlow'))
$manifestPath = Join-Path $root 'package-manifest.json'
if (Test-Path -LiteralPath $manifestPath) {
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    foreach ($entry in $manifest.files) {
        $file = [IO.Path]::GetFullPath((Join-Path $root $entry.path))
        if (-not $file.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid uninstall file path.' }
        if (Test-Path -LiteralPath $file -PathType Leaf) { Remove-Item -LiteralPath $file -Force }
    }
    Remove-Item -LiteralPath $manifestPath -Force
}
foreach($name in @('LumaFlow.url','LumaFlow.lnk')) {
    $shortcut=Join-Path ([Environment]::GetFolderPath('Desktop')) $name
    if(Test-Path -LiteralPath $shortcut){Remove-Item -LiteralPath $shortcut}
}
if ($RemoveSettings) {
    $data = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'LumaFlow'))
    $expected = [IO.Path]::Combine([IO.Path]::GetFullPath($env:LOCALAPPDATA),'LumaFlow')
    if ($data -ne $expected) { throw 'Unexpected settings directory.' }
    if (Test-Path -LiteralPath $data) { if ((Get-Item -LiteralPath $data).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Settings directory is a link.' }; Remove-Item -LiteralPath $data -Recurse -Force }
}
'Application registration and owned runtime files removed. Unrecognized files/backups and the shared PawnIO driver are retained.'
