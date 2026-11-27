param([string]$SessionDirectory)
$ErrorActionPreference='Stop'
if(-not $SessionDirectory){$SessionDirectory=Join-Path $env:LOCALAPPDATA ('LumaFlow-Test/performance-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))}
$allowed=[IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'LumaFlow-Test'))+'\'
if(-not [IO.Path]::GetFullPath($SessionDirectory).StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected test directory'}
New-Item -ItemType Directory -Path $SessionDirectory -Force|Out-Null
$status=Join-Path $SessionDirectory 'approval.json'
try{
    @{stage='requesting'}|ConvertTo-Json|Set-Content $status
    $script=Join-Path (Split-Path $PSScriptRoot) 'tests/Measure-NativePerformance.ps1'
    $process=Start-Process powershell.exe -Verb RunAs -WindowStyle Hidden -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$script+'"'),'-SessionDirectory',('"'+$SessionDirectory+'"')) -PassThru
    @{stage='approved'}|ConvertTo-Json|Set-Content $status
    $process.WaitForExit()
    @{stage='finished';exitCode=$process.ExitCode}|ConvertTo-Json|Set-Content $status
}catch{@{stage='canceled-or-failed';error=$_.Exception.Message}|ConvertTo-Json|Set-Content $status}
