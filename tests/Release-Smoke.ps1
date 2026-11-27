#Requires -Version 7.2
param([string]$Archive,[switch]$Rebuild)
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot
$version=([xml](Get-Content (Join-Path $repo 'src/LumaFlow.csproj') -Raw)).Project.PropertyGroup.Version
if(-not $Archive){$Archive=Join-Path (Split-Path $repo) ("LumaFlow-$version-Windows-x64.zip")}
$Archive=[IO.Path]::GetFullPath($Archive)
$scratch=Join-Path $PSScriptRoot ('.scratch-release-'+[Guid]::NewGuid().ToString('N'))
$process=$null
$checks=0
function Check([bool]$Condition,[string]$Message){if(-not $Condition){throw $Message};$script:checks++;Write-Output "PASS: $Message"}
try {
    $expected=((Get-Content -LiteralPath ($Archive+'.sha256') -Raw).Trim() -split '\s+')[0]
    Check ((Get-FileHash -LiteralPath $Archive -Algorithm SHA256).Hash -eq $expected) 'Archive checksum matches'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip=[IO.Compression.ZipFile]::OpenRead($Archive)
    try {
        Check (@($zip.Entries|Where-Object {$_.FullName -match '(^|/)(settings\.json|\.git|node_modules|bin|obj|\.scratch[^/]*)(/|$)|diagnostics-session|result\.txt$'}).Count -eq 0) 'Archive excludes settings, scratch, caches and private repository state'
        foreach($entry in $zip.Entries){
            $destination=[IO.Path]::GetFullPath((Join-Path $scratch $entry.FullName))
            if(-not $destination.StartsWith([IO.Path]::GetFullPath($scratch)+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Unsafe archive path'}
        }
    } finally {$zip.Dispose()}
    Expand-Archive -LiteralPath $Archive -DestinationPath $scratch
    $extracted=Join-Path $scratch 'LumaFlow'
    . (Join-Path $extracted 'tools/Installer.Common.ps1')
    $package=Get-LumaFlowPackage (Join-Path $extracted 'app')
    Check ($package.version -eq $version) 'Extracted runtime manifest validates'
    Check ((Test-Path (Join-Path $extracted 'src/LumaFlow.csproj')) -and (Test-Path (Join-Path $extracted 'LICENSE'))) 'Corresponding source and license included'
    $asset=Join-Path $extracted 'app/wwwroot/ui.js'
    $original=[IO.File]::ReadAllBytes($asset)
    try {
        [IO.File]::AppendAllText($asset,'/* corruption fixture */')
        $rejected=$false
        try {Get-LumaFlowPackage (Join-Path $extracted 'app')|Out-Null} catch {$rejected=$true}
        Check $rejected 'Modified runtime asset rejected before installation'
    } finally {[IO.File]::WriteAllBytes($asset,$original)}
    if($Rebuild){
        & (Join-Path $extracted 'Build.ps1')
        if($LASTEXITCODE -ne 0){throw 'Clean extracted build failed'}
        $package=Get-LumaFlowPackage (Join-Path $extracted 'app')
        Check ($package.version -eq $version) 'Build succeeds from extracted source without repository caches'
    }
    & (Join-Path $extracted 'tests/Refactor-Api.ps1')
    Check $true 'Extracted runtime passes isolated HTTP integration'
    $data=Join-Path $scratch 'recovery-data'
    New-Item -ItemType Directory -Path $data|Out-Null
    [IO.File]::WriteAllText((Join-Path $data 'settings.json'),'{broken')
    [IO.File]::WriteAllText((Join-Path $data 'settings.json.bak'),'{"LanEnabled":false,"FanRoles":{"saved-test-header":"case"}}')
    $listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
    $listener.Start();$port=$listener.LocalEndpoint.Port;$listener.Stop()
    $arguments=@('--diagnostics-only','--port',"$port",'--data-directory',('"'+$data+'"'))
    $process=Start-Process -FilePath (Join-Path $extracted 'app/LumaFlow.exe') -ArgumentList $arguments -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $scratch 'recovery-stdout.log') -RedirectStandardError (Join-Path $scratch 'recovery-stderr.log')
    Wait-LumaFlow $port $package.version
    $base="http://127.0.0.1:$port"
    $token=(Invoke-RestMethod "$base/api/bootstrap").token
    $headers=@{Authorization="Bearer $token"}
    $state=Invoke-RestMethod "$base/api/state" -Headers $headers
    Check ($state.status -match 'damaged') 'Startup reports recovered settings'
    $saved=Get-Content (Join-Path $data 'settings.json') -Raw|ConvertFrom-Json
    Check ($saved.FanRoles.'saved-test-header' -eq 'case') 'Startup restores known-good backup assignments'
    Check (@(Get-ChildItem -LiteralPath $data -Filter 'settings.json.corrupt-*').Count -eq 1) 'Damaged settings retained for diagnosis'
    $cases=@(
        @('/api/fan','{}'),@('/api/fan','{"id":"missing","rule":null}'),
        @('/api/fan/role','{}'),@('/api/fan/feedback','{}'),
        @('/api/lighting','{"mode":null,"color":null}'),@('/api/rgb/leds','{}'),@('/api/rgb/layout','{}'),
        @('/api/studio/mapping','{}'),@('/api/studio/mapping','{"groups":[null]}'),
        @('/api/studio/scene','{}'),@('/api/studio/preview','{}'),
        @('/api/studio/preview','{"scene":null,"layout":null}'),@('/api/sensors/vrm','{"id":"missing"}'))
    foreach($case in $cases){
        $response=Invoke-WebRequest ($base+$case[0]) -Method Post -Headers $headers -ContentType application/json -Body $case[1] -SkipHttpErrorCheck
        Check ($response.StatusCode -eq 400) ("Malformed input rejected: "+$case[0]+' '+$case[1])
    }
    $oversized=Invoke-WebRequest "$base/api/studio/mapping" -Method Post -Headers $headers -ContentType application/json -Body ('{"padding":"'+('x'*140000)+'"}') -SkipHttpErrorCheck
    Check ($oversized.StatusCode -eq 413) 'Oversized request rejected'
    $second=Start-Process -FilePath (Join-Path $extracted 'app/LumaFlow.exe') -ArgumentList $arguments -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $scratch 'collision-stdout.log') -RedirectStandardError (Join-Path $scratch 'collision-stderr.log')
    try {
        Check ($second.WaitForExit(15000) -and $second.ExitCode -ne 0) 'Occupied port fails startup without displacing listener'
        Check ((Invoke-RestMethod "$base/health").version -eq $package.version) 'Original listener survives port collision'
    } finally {if(-not $second.HasExited){$second.Kill();$second.WaitForExit()}}
    Stop-LumaFlow $port
    Check $process.HasExited 'Normal diagnostic shutdown exits process'
    Write-Output "Release smoke suite: $checks checks passed; no hardware services started."
} finally {
    if($process -and -not $process.HasExited){try{Stop-LumaFlow $port}catch{$process.Kill();$process.WaitForExit()}}
    if(Test-Path -LiteralPath $scratch){
        $resolved=[IO.Path]::GetFullPath($scratch)
        if(-not $resolved.StartsWith([IO.Path]::GetFullPath($PSScriptRoot)+'\.scratch-release-',[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected cleanup path'}
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
