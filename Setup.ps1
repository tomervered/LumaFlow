param([ValidateRange(1024,65535)][int]$Port = 5278,[switch]$EnableLan,[switch]$InstallDriver)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools/Installer.Common.ps1')
Assert-LumaFlowAdministrator
$package = Get-LumaFlowPackage (Join-Path $PSScriptRoot 'app')
$installDir = Join-Path $env:ProgramFiles 'LumaFlow'
$source = Join-Path $PSScriptRoot 'app'
$dataDir = Join-Path $env:LOCALAPPDATA 'LumaFlow'
New-Item -ItemType Directory -Path $dataDir -Force | Out-Null
$files = @($package.files.path) + 'package-manifest.json'
$backup = Join-Path $dataDir ('install-backup-' + (Get-Date -Format yyyyMMdd-HHmmss))
$oldTask = Get-ScheduledTask -TaskName 'LumaFlow' -ErrorAction SilentlyContinue
$oldTaskXml = if ($oldTask) { Export-ScheduledTask -TaskName 'LumaFlow' } else { $null }
$copied = $false
$oldPort = Get-LumaFlowPort
$oldVersion = $null
$oldRemote = @(Get-NetFirewallRule -Name 'LumaFlow-Web' -ErrorAction SilentlyContinue | Get-NetFirewallAddressFilter | Select-Object -ExpandProperty RemoteAddress)
try {
    if (Get-NetTCPConnection -LocalPort $oldPort -State Listen -ErrorAction SilentlyContinue) {
        $health = Invoke-RestMethod "http://127.0.0.1:$oldPort/health" -TimeoutSec 3
        if ($health.app -ne 'LumaFlow') { throw "Port $oldPort is occupied by another application." }
        $oldVersion = $health.version
        if (-not $PSBoundParameters.ContainsKey('EnableLan')) { $existingNetwork = (Invoke-RestMethod "http://127.0.0.1:$oldPort/api/network" -Headers @{Authorization=('Bearer '+(Invoke-RestMethod "http://127.0.0.1:$oldPort/api/bootstrap").token)}); $EnableLan = if ($null -eq $existingNetwork.lanEnabled) { $true } else { [bool]$existingNetwork.lanEnabled } }
    }
    if ($Port -ne $oldPort -and (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue)) { throw "Port $Port is occupied." }
    if ($InstallDriver -and -not (Test-Path -LiteralPath (Join-Path $env:ProgramFiles 'PawnIO/PawnIOLib.dll'))) {
        $driver = Join-Path $dataDir 'PawnIO_setup.exe'
        Invoke-WebRequest 'https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe' -OutFile $driver -UseBasicParsing
        if ((Get-FileHash -LiteralPath $driver -Algorithm SHA256).Hash -ne '1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032' -or (Get-AuthenticodeSignature -LiteralPath $driver).Status -ne 'Valid') { throw 'Driver integrity or signature check failed.' }
        $driverProcess = Start-Process -FilePath $driver -Wait -PassThru
        if ($driverProcess.ExitCode -eq 3010) { throw 'PawnIO requests a restart. Restart Windows and rerun setup.' }
        if ($driverProcess.ExitCode -ne 0 -or -not (Test-Path -LiteralPath (Join-Path $env:ProgramFiles 'PawnIO/PawnIOLib.dll'))) { throw 'PawnIO installation was not completed.' }
    }
    $subnets = @()
    if ($EnableLan) {
        $lan = @(Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.AddressState -eq 'Preferred' -and ($_.IPAddress -like '192.168.*' -or $_.IPAddress -like '10.*' -or $_.IPAddress -match '^172\.(1[6-9]|2[0-9]|3[01])\.') })
        if (-not $lan.Count) { throw 'No private IPv4 LAN found. Run setup without -EnableLan for local-only access.' }
        $subnets = @($lan | ForEach-Object { $bytes = [Net.IPAddress]::Parse($_.IPAddress).GetAddressBytes(); $prefix = $_.PrefixLength; for ($i=0; $i -lt 4; $i++) { $bits = [Math]::Min(8,[Math]::Max(0,$prefix-8*$i)); $mask = if ($bits -eq 0) {0} else {(255 -shl (8-$bits)) -band 255}; $bytes[$i] = $bytes[$i] -band $mask }; "$([Net.IPAddress]::new($bytes))/$prefix" } | Select-Object -Unique)
    }
    foreach ($file in $files) { if (Test-Path -LiteralPath (Join-Path $installDir $file)) { Copy-LumaFlowFiles $installDir $backup @($file) } }
    Stop-LumaFlow $oldPort
    $copied = $true
    Copy-LumaFlowFiles $source $installDir $files
    Get-LumaFlowPackage $installDir | Out-Null
    $exe = Join-Path $installDir 'LumaFlow.exe'
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent().Name
    $action = New-ScheduledTaskAction -Execute $exe -WorkingDirectory $installDir -Argument ("--background --port $Port --lan-enabled " + ([bool]$EnableLan).ToString().ToLowerInvariant())
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $identity
    $principal = New-ScheduledTaskPrincipal -UserId $identity -LogonType Interactive -RunLevel Highest
    $taskSettings = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew
    Register-ScheduledTask -TaskName 'LumaFlow' -Action $action -Trigger $trigger -Principal $principal -Settings $taskSettings -Description 'LumaFlow local hardware dashboard' -Force | Out-Null
    Start-ScheduledTask -TaskName 'LumaFlow'
    Wait-LumaFlow $Port $package.version
    Get-NetFirewallRule -Name 'LumaFlow-Web','LumaFlow-Discovery' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    if ($EnableLan) {
        New-NetFirewallRule -Name 'LumaFlow-Web' -DisplayName 'LumaFlow private LAN dashboard' -Direction Inbound -Action Allow -Protocol TCP -LocalPort $Port -Program $exe -RemoteAddress $subnets -Profile Private,Domain | Out-Null
        New-NetFirewallRule -Name 'LumaFlow-Discovery' -DisplayName 'LumaFlow discovery' -Direction Inbound -Action Allow -Protocol UDP -LocalPort 5353 -Program $exe -RemoteAddress $subnets -Profile Private,Domain | Out-Null
    }
    @{port=$Port;version=$package.version;lanEnabled=[bool]$EnableLan} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $dataDir 'installation.json')
    $shell=New-Object -ComObject WScript.Shell
    $shortcut=$shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) 'LumaFlow.lnk'))
    $shortcut.TargetPath=$exe;$shortcut.Arguments="--port $Port";$shortcut.WorkingDirectory=$installDir;$shortcut.Save()
    $legacyShortcut=Join-Path ([Environment]::GetFolderPath('Desktop')) 'LumaFlow.url'
    if((Test-Path -LiteralPath $legacyShortcut) -and (Get-Content -LiteralPath $legacyShortcut -Raw) -match ('URL=http://(127\.0\.0\.1|localhost):'+$oldPort+'/')){
        Copy-Item -LiteralPath $legacyShortcut -Destination (Join-Path $backup 'desktop-shortcut.url') -Force
        Remove-Item -LiteralPath $legacyShortcut
    }
    "Installed $($package.version) on port $Port. LAN access: $([bool]$EnableLan)." | Set-Content -LiteralPath (Join-Path $dataDir 'setup-result.txt')
    $auth=Invoke-RestMethod "http://127.0.0.1:$Port/api/bootstrap"
    Invoke-RestMethod "http://127.0.0.1:$Port/api/desktop/show" -Method Post -Headers @{Authorization=("Bearer "+$auth.token)}|Out-Null
} catch {
    $failure = $_
    if ($copied) {
        try {
            Stop-LumaFlow $Port
            foreach ($file in $files) { if (Test-Path -LiteralPath (Join-Path $backup $file)) { Copy-LumaFlowFiles $backup $installDir @($file) } }
            Get-NetFirewallRule -Name 'LumaFlow-Web','LumaFlow-Discovery' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
            if ($oldTaskXml) {
                Register-ScheduledTask -TaskName 'LumaFlow' -Xml $oldTaskXml -Force | Out-Null
                if ($oldRemote.Count) {
                    New-NetFirewallRule -Name 'LumaFlow-Web' -DisplayName 'LumaFlow private LAN dashboard' -Direction Inbound -Action Allow -Protocol TCP -LocalPort $oldPort -Program (Join-Path $installDir 'LumaFlow.exe') -RemoteAddress $oldRemote -Profile Private,Domain | Out-Null
                    New-NetFirewallRule -Name 'LumaFlow-Discovery' -DisplayName 'LumaFlow discovery' -Direction Inbound -Action Allow -Protocol UDP -LocalPort 5353 -Program (Join-Path $installDir 'LumaFlow.exe') -RemoteAddress $oldRemote -Profile Private,Domain | Out-Null
                }
                Start-ScheduledTask -TaskName 'LumaFlow'
            } else { Get-ScheduledTask -TaskName 'LumaFlow' -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false }
        } catch { "Rollback needs attention: $($_.Exception.Message). Backup: $backup" | Add-Content -LiteralPath (Join-Path $dataDir 'setup-result.txt') }
    }
    $failure | Out-String | Add-Content -LiteralPath (Join-Path $dataDir 'setup-result.txt')
    throw $failure
}
