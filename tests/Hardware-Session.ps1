#Requires -Version 5.1
param([Parameter(Mandatory=$true)][string]$SessionDirectory,[ValidateRange(5,120)][int]$DurationMinutes=45,[string]$ProfileSource)
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot
. (Join-Path $repo 'tools/Installer.Common.ps1')
Assert-LumaFlowAdministrator
$package=Get-LumaFlowPackage (Join-Path $repo 'app')
$session=[IO.Path]::GetFullPath($SessionDirectory)
$allowed=[IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'LumaFlow-Test'))+'\'
if(-not $session.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase)){throw 'Test profiles must be under the current user LumaFlow-Test directory.'}
if($ProfileSource -and -not [IO.Path]::GetFullPath($ProfileSource).StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase)){throw 'Resumed test settings must be under LumaFlow-Test.'}
New-Item -ItemType Directory -Path $session -Force|Out-Null
$metadata=Join-Path $session 'session.json'
$base='http://127.0.0.1:5278'
$preview=$null;$dailyStopped=$false;$lighting=$null;$rules=@()
function Record([string]$Status,[string]$ErrorText=''){
    @{status=$Status;version=$package.version;port=5278;expires=$expires;error=$ErrorText}|ConvertTo-Json|Set-Content -LiteralPath $metadata
}
$expires=(Get-Date).AddMinutes($DurationMinutes).ToString('o')
try {
    $health=Invoke-RestMethod "$base/health" -TimeoutSec 3
    if($health.app -ne 'LumaFlow' -or $health.version -ne '1.5.1'){throw 'Expected the daily 1.5.1 application on port 5278.'}
    $auth=(Invoke-RestMethod "$base/api/bootstrap").token
    $headers=@{Authorization="Bearer $auth"}
    $before=Invoke-RestMethod "$base/api/state?sensors=true" -Headers $headers
    $lighting=$before.lighting
    $rules=@($before.fans|Where-Object {$null -ne $_.rule})
    $profile=Join-Path $session 'profile'
    New-Item -ItemType Directory -Path $profile|Out-Null
    $source=if($ProfileSource){$ProfileSource}else{Join-Path $env:LOCALAPPDATA 'LumaFlow/settings.json'}
    Copy-Item -LiteralPath $source -Destination (Join-Path $profile 'settings.json')
    $before|ConvertTo-Json -Depth 50|Set-Content -LiteralPath (Join-Path $session 'before-private.json')
    Record 'switching'
    Stop-LumaFlow 5278
    $dailyStopped=$true
    $argsList=@('--background','--port','5278','--lan-enabled','true','--data-directory',('"'+$profile+'"'))
    $preview=Start-Process -FilePath (Join-Path $repo 'app/LumaFlow.exe') -ArgumentList $argsList -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $session 'stdout.log') -RedirectStandardError (Join-Path $session 'stderr.log')
    Wait-LumaFlow 5278 $package.version
    Record 'ready'
    while(-not $preview.HasExited -and (Get-Date) -lt [datetime]$expires -and -not (Test-Path -LiteralPath (Join-Path $session 'stop.request'))){Start-Sleep -Seconds 2}
} catch {Record 'failed' $_.Exception.Message}
finally {
    if($dailyStopped){
        try {
            Record 'restoring'
            if($preview -and -not $preview.HasExited){Stop-LumaFlow 5278}
            Start-ScheduledTask -TaskName 'LumaFlow'
            Wait-LumaFlow 5278 '1.5.1'
            $headers=@{Authorization=('Bearer '+(Invoke-RestMethod "$base/api/bootstrap").token)}
            if($lighting){Invoke-RestMethod "$base/api/lighting" -Method Post -Headers $headers -ContentType application/json -Body ($lighting|ConvertTo-Json -Depth 30)|Out-Null}
            foreach($fan in $rules){Invoke-RestMethod "$base/api/fan" -Method Post -Headers $headers -ContentType application/json -Body (@{id=$fan.id;rule=$fan.rule}|ConvertTo-Json -Depth 30)|Out-Null}
            Record 'restored'
        } catch {Record 'restore-failed' $_.Exception.Message}
    }
}
