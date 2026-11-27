$ErrorActionPreference = 'Stop'
$base = 'http://localhost:5278'
$auth = Invoke-RestMethod "$base/api/bootstrap"
$headers = @{ Authorization = "Bearer $($auth.token)" }
function Check-Status($path, $expected, $extra = @{}, $method = 'GET', $body = $null) {
    $params = @{ Uri = "$base$path"; Headers = $extra; Method = $method; SkipHttpErrorCheck = $true }
    if ($null -ne $body) { $params.Body = $body; $params.ContentType = 'application/json' }
    $r = Invoke-WebRequest @params
    if ($r.StatusCode -ne $expected) { throw "$path expected $expected but received $($r.StatusCode): $($r.Content)" }
    Write-Output "PASS: $method $path -> $expected"
}
Check-Status '/health' 200
Check-Status '/api/state' 401
Check-Status '/api/state' 401 @{Authorization='Bearer invalid'}
Check-Status '/api/state' 403 @{Authorization=$headers.Authorization;Origin='https://untrusted.example'}
Check-Status '/api/bootstrap' 403 @{Origin='https://untrusted.example'}
Check-Status '/health' 403 @{Host='untrusted.example:5278'}
Check-Status '/api/state' 200 $headers
Check-Status '/api/history' 200 $headers
Check-Status '/api/network' 200 $headers
Check-Status '/api/pair' 200 $headers
Check-Status '/api/lighting' 400 $headers 'POST' '{"effect":"unknown","color":"#ffffff","brightness":50,"speed":40,"enabled":false}'
Check-Status '/api/lighting' 400 $headers 'POST' '{"effect":"static","color":"#ffffff","brightness":500,"speed":40,"enabled":false}'
Check-Status '/api/fan' 400 $headers 'POST' '{"id":"nonexistent","rule":{"mode":"manual","source":"cpu","speed":0,"minimum":0,"critical":85,"points":[{"temperature":30,"speed":35},{"temperature":80,"speed":100}]}}'
$state = Invoke-RestMethod "$base/api/state" -Headers $headers
if ($state.sensors | Where-Object { $_.type -eq 'Temperature' -and $null -ne $_.value -and $_.value -le 0 }) { throw 'Zero temperature is being exposed as valid telemetry.' }
Write-Output 'PASS: No invalid zero-temperature readings'
Write-Output "Hardware: $($state.sensors.Count) sensors, $($state.fans.Count) controls, admin=$($state.isAdmin)"
