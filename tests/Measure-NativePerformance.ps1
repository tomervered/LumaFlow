param([Parameter(Mandatory=$true)][string]$SessionDirectory)
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot
. (Join-Path $repo 'tools/Installer.Common.ps1')
Assert-LumaFlowAdministrator
$package=Get-LumaFlowPackage (Join-Path $repo 'app')
$root=[IO.Path]::GetFullPath($SessionDirectory)
if(-not $root.StartsWith([IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'LumaFlow-Test'))+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected measurement directory'}
New-Item -ItemType Directory -Path $root -Force|Out-Null
$daily='http://127.0.0.1:5278';$base='http://127.0.0.1:58402';$started=$false;$preview=$null;$results=@()
function State([string]$stage){@{stage=$stage;results=$results}|ConvertTo-Json -Depth 8|Set-Content (Join-Path $root 'measurement.json')}
function MeasureMode([string]$mode,[bool]$view=$false){
    State $mode
    $p=Get-Process -Id $preview.Id;$cpu=$p.TotalProcessorTime.TotalSeconds;$watch=[Diagnostics.Stopwatch]::StartNew()
    $sampleCount=if($mode -in @('dormant','static-lighting-idle')){15}else{5}
    foreach($n in 1..$sampleCount){if($view){Invoke-RestMethod "$base/api/state?view=overview" -Headers $headers|Out-Null};Start-Sleep -Seconds 2}
    $p.Refresh();$studio=Invoke-RestMethod "$base/api/studio" -Headers $headers
    $script:results+=@{mode=$mode;seconds=$watch.Elapsed.TotalSeconds;cpuPercentOneCore=($p.TotalProcessorTime.TotalSeconds-$cpu)/$watch.Elapsed.TotalSeconds*100;workingSetMiB=$p.WorkingSet64/1MB;privateMiB=$p.PrivateMemorySize64/1MB;fps=$studio.fps;inputLevel=$studio.input.level;capture=$studio.capture}
    State $mode
}
try{
    if((Invoke-RestMethod "$daily/health").version -ne '1.5.1'){throw 'Expected the restored daily app'}
    $owner=@{Authorization=('Bearer '+(Invoke-RestMethod "$daily/api/bootstrap").token)}
    $old=Invoke-RestMethod "$daily/api/state" -Headers $owner
    if(@($old.fans|Where-Object {$null -ne $_.rule}).Count){throw 'Release active fan rules before benchmark'}
    $profile=Join-Path $root 'profile';New-Item -ItemType Directory $profile|Out-Null
    Copy-Item (Join-Path $env:LOCALAPPDATA 'LumaFlow/settings.json') (Join-Path $profile 'settings.json')
    Stop-LumaFlow 5278;$started=$true
    $preview=Start-Process (Join-Path $repo 'app/LumaFlow.exe') -ArgumentList @('--background','--port','58402','--lan-enabled','false','--data-directory',('"'+$profile+'"')) -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $root 'stdout.log') -RedirectStandardError (Join-Path $root 'stderr.log')
    Wait-LumaFlow 58402 $package.version
    $headers=@{Authorization=('Bearer '+(Invoke-RestMethod "$base/api/bootstrap").token)}
    State 'waiting-for-idle';Start-Sleep -Seconds 17
    MeasureMode 'dormant'
    MeasureMode 'visible-dashboard' $true
    Invoke-RestMethod "$base/api/lighting" -Headers $headers -Method Post -ContentType application/json -Body '{"effect":"static","color":"#0068ff","brightness":25,"speed":40,"enabled":true}'|Out-Null
    State 'waiting-for-static-idle';Start-Sleep -Seconds 15
    MeasureMode 'static-lighting-idle'
    $studio=Invoke-RestMethod "$base/api/studio" -Headers $headers
    foreach($presetId in @('music-flow','screen')){
        $scene=($studio.presets|Where-Object id -eq $presetId).scene
        Invoke-RestMethod "$base/api/studio/scene" -Headers $headers -Method Post -ContentType application/json -Body (@{scene=$scene;enabled=$true;brightness=25;speed=40}|ConvertTo-Json -Depth 15)|Out-Null
        Start-Sleep -Seconds 3
        MeasureMode $presetId
    }
    State 'complete'
}catch{State ('failed: '+$_.Exception.Message)}
finally{
    if($started){try{if($preview -and -not $preview.HasExited){Stop-LumaFlow 58402};Start-ScheduledTask LumaFlow;Wait-LumaFlow 5278 '1.5.1';$owner=@{Authorization=('Bearer '+(Invoke-RestMethod "$daily/api/bootstrap").token)};Invoke-RestMethod "$daily/api/lighting" -Headers $owner -Method Post -ContentType application/json -Body ($old.lighting|ConvertTo-Json -Depth 15)|Out-Null;@{restored=$true}|ConvertTo-Json|Set-Content (Join-Path $root 'restoration.json')}catch{@{error=$_.Exception.Message}|ConvertTo-Json|Set-Content (Join-Path $root 'restoration.json')}}
}
