param([int]$Port)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools/Installer.Common.ps1')
$result = Join-Path $PSScriptRoot 'app-update-result.txt'
$target = Join-Path $env:ProgramFiles 'LumaFlow'
$source = Join-Path $PSScriptRoot 'app'
$stopped = $false
try {
    Assert-LumaFlowAdministrator
    if (-not $Port) { $Port = Get-LumaFlowPort }
    $package = Get-LumaFlowPackage $source
    $files = @($package.files.path) + 'package-manifest.json'
    $oldVersion = (Invoke-RestMethod "http://127.0.0.1:$Port/health" -TimeoutSec 3).version
    $backup = Join-Path $target ('update-backup-' + (Get-Date -Format yyyyMMdd-HHmmss))
    foreach ($file in $files) { if (Test-Path -LiteralPath (Join-Path $target $file)) { Copy-LumaFlowFiles $target $backup @($file) } }
    Stop-LumaFlow $Port
    $stopped = $true
    Copy-LumaFlowFiles $source $target $files
    Get-LumaFlowPackage $target | Out-Null
    Start-ScheduledTask -TaskName 'LumaFlow'
    Wait-LumaFlow $Port $package.version
    "Updated to $($package.version). Settings and startup/network policy retained." | Set-Content -LiteralPath $result
} catch {
    $failure = $_
    if ($stopped) {
        try {
            # Try stopping a failed candidate even if it still owns the listener.
            Stop-LumaFlow $Port
            foreach ($file in $files) { if (Test-Path -LiteralPath (Join-Path $backup $file)) { Copy-LumaFlowFiles $backup $target @($file) } }
            Start-ScheduledTask -TaskName 'LumaFlow'
            Wait-LumaFlow $Port $oldVersion
        } catch { "Rollback needs attention: $($_.Exception.Message). Backup: $backup" | Add-Content -LiteralPath $result }
    }
    $failure | Out-String | Add-Content -LiteralPath $result
    exit 1
}
