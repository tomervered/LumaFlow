#Requires -Version 7.2
param([switch]$KeepRunning)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
. (Join-Path $root 'tools/Installer.Common.ps1')
$package = Get-LumaFlowPackage (Join-Path $root 'app')
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$listener.Start(); $port = $listener.LocalEndpoint.Port; $listener.Stop()
$scratch = Join-Path $PSScriptRoot ('.scratch-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $scratch | Out-Null
$process = $null
$keepSuccessfulPreview = $false
try {
    $arguments = @('--diagnostics-only','--port',"$port",'--data-directory',('"'+$scratch+'"'))
    $process = Start-Process -FilePath (Join-Path $root 'app/LumaFlow.exe') -ArgumentList $arguments -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $scratch 'stdout.log') -RedirectStandardError (Join-Path $scratch 'stderr.log')
    Wait-LumaFlow $port $package.version
    $base = "http://127.0.0.1:$port"
    $health = Invoke-RestMethod "$base/health"
    if (-not $health.diagnosticsOnly) { throw 'API test server did not disable hardware.' }
    $auth = Invoke-RestMethod "$base/api/bootstrap"
    $headers = @{Authorization="Bearer $($auth.token)"}
    $state = Invoke-RestMethod "$base/api/state" -Headers $headers
    if ($state.sensors.Count -or $state.fans.Count -or $state.rgb.devices.Count) { throw 'Diagnostic test unexpectedly discovered hardware.' }
    function Expect([string]$Path,[int]$Status,[hashtable]$Extra=@{},[string]$Method='GET',[string]$Body='') {
        $request=@{Uri="$base$Path";Headers=$Extra;Method=$Method;SkipHttpErrorCheck=$true}
        if ($Body) { $request.Body=$Body;$request.ContentType='application/json' }
        $response=Invoke-WebRequest @request
        if ($response.StatusCode -ne $Status) { throw "$Method $Path expected $Status but got $($response.StatusCode)." }
    }
    Expect '/api/state' 401
    Expect '/api/state' 401 @{Authorization='Bearer invalid'}
    Expect '/api/state' 403 @{Authorization=$headers.Authorization;Origin='https://untrusted.example'}
    Expect '/health' 403 @{Host='untrusted.example'}
    Expect '/api/state' 200 $headers
    Expect '/api/history' 200 $headers
    Expect '/api/studio' 200 $headers
    Expect '/api/paired-devices' 200 $headers
    Expect '/api/fan' 400 $headers 'POST' '{"id":"missing","rule":{"mode":"manual","source":"cpu","speed":0,"minimum":0,"critical":85,"targetRpm":1000,"points":[{"temperature":30,"speed":0},{"temperature":80,"speed":100}]}}'
    $network = Invoke-RestMethod "$base/api/network" -Headers $headers
    if ($network.lanEnabled -or $network.urls.Count -or $network.PSObject.Properties.Name -contains 'thermolinkPort') { throw 'Diagnostic network policy is incorrect.' }
    Expect '/api/pair' 400 $headers
    for ($attempt=0; $attempt -lt 10; $attempt++) { Expect '/api/session' 400 @{} 'POST' '{"key":"invalid"}' }
    Expect '/api/session' 429 @{} 'POST' '{"key":"invalid"}'
    $script = Invoke-WebRequest "$base/ui.js?v=$($package.version)"
    if ($script.Headers.'Cache-Control' -notmatch 'immutable') { throw 'Versioned cache policy missing.' }
    Write-Output 'PASS: hardware-disabled HTTP checks, authentication, host/origin rejection, fan validation, local-only mode, pairing rate limit, and asset caching.'
    if ($KeepRunning) {
        @{port=$port;pid=$process.Id;dataDirectory=$scratch;version=$package.version} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $root 'diagnostics-session.json')
        Write-Output "Diagnostic preview: http://127.0.0.1:$port/"
        $keepSuccessfulPreview = $true
    }
} finally {
    if (-not $keepSuccessfulPreview -and $process) {
        try { Stop-LumaFlow $port } catch { if (-not $process.HasExited) { Stop-Process -Id $process.Id } }
    }
    if (-not $keepSuccessfulPreview -and (Test-Path -LiteralPath $scratch)) {
        $resolved=[IO.Path]::GetFullPath($scratch)
        if (-not $resolved.StartsWith([IO.Path]::GetFullPath($PSScriptRoot)+'\.scratch-',[StringComparison]::OrdinalIgnoreCase)) { throw 'Unexpected scratch path.' }
        for($attempt=0;;$attempt++){try{Remove-Item -LiteralPath $resolved -Recurse -Force;break}catch [IO.IOException]{if($attempt -ge 10){throw};Start-Sleep -Milliseconds 200}}
    }
}
