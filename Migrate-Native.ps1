$ErrorActionPreference = 'Stop'
$backupRoot = Join-Path $env:LOCALAPPDATA ('LumaFlow\native-migration-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
$configPath = Join-Path $env:APPDATA 'OpenRGB\OpenRGB.json'
if (Test-Path -LiteralPath $configPath) { Copy-Item -LiteralPath $configPath -Destination (Join-Path $backupRoot 'OpenRGB.json') }
$processes = @(Get-CimInstance Win32_Process -Filter "name='OpenRGB.exe'")
foreach ($process in $processes) {
    if ($process.ExecutablePath -ne 'C:\Program Files\OpenRGB\OpenRGB.exe') { throw 'An unexpected OpenRGB executable is running. Native migration stopped.' }
    Stop-Process -Id $process.ProcessId -ErrorAction Stop
}
if (Test-Path -LiteralPath $configPath) {
    $config = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
    $config.AutoStart.enabled = $false
    $config.AutoStart.setserver = $false
    $config.AutoStart.setclient = $false
    [IO.File]::WriteAllText($configPath, ($config | ConvertTo-Json -Depth 100), [Text.UTF8Encoding]::new($false))
}
$startupLink = Join-Path ([Environment]::GetFolderPath('Startup')) 'OpenRGB.lnk'
if (Test-Path -LiteralPath $startupLink) {
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut($startupLink)
    if ($link.TargetPath -eq 'C:\Program Files\OpenRGB\OpenRGB.exe') {
        Copy-Item -LiteralPath $startupLink -Destination (Join-Path $backupRoot 'OpenRGB.lnk')
        Rename-Item -LiteralPath $startupLink -NewName 'OpenRGB.lnk.disabled-by-LumaFlow'
    }
}
"Native RGB migration backup: $backupRoot" | Set-Content -LiteralPath (Join-Path $env:LOCALAPPDATA 'LumaFlow\native-migration-result.txt')
& (Join-Path $PSScriptRoot 'Setup.ps1')
