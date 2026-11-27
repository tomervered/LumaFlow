$ErrorActionPreference='Stop'
$base='http://localhost:5278'
$health=Invoke-RestMethod "$base/health"
if($health.version -ne '1.5.1'){throw 'Install the prepared 1.5.1 build using SETUP.cmd first.'}
$auth=Invoke-RestMethod "$base/api/bootstrap"
$headers=@{Authorization="Bearer $($auth.token)"}
$full=Invoke-RestMethod "$base/api/state" -Headers $headers
$summary=Invoke-RestMethod "$base/api/state?view=overview" -Headers $headers
$cooling=Invoke-RestMethod "$base/api/state?view=cooling" -Headers $headers
if($summary.sensors.Count -gt $full.sensors.Count){throw 'Summary grew beyond full readings.'}
$sources=@($full.sensors|Where-Object type -eq Temperature|ForEach-Object id)
$coolingSources=@($cooling.sensors|Where-Object type -eq Temperature|ForEach-Object id)
if(Compare-Object $sources $coolingSources){throw 'A cooling temperature source is missing.'}
$history=Invoke-RestMethod "$base/api/history" -Headers $headers
if($history.Count){$since=[Uri]::EscapeDataString($history[-1].time);$delta=Invoke-RestMethod "$base/api/history?since=$since" -Headers $headers;if(@($delta|Where-Object{[DateTimeOffset]$_.time -le [DateTimeOffset]$history[-1].time}).Count){throw 'History delta repeats older samples.'}}
$studio=Invoke-RestMethod "$base/api/studio" -Headers $headers
if($studio.effects.Count -ne 14 -or $studio.presets.Count -ne 12){throw 'Missing effects or presets.'}
$body=@{scene=$studio.scene;layout=$studio.layout;time=2;compact=$true}|ConvertTo-Json -Depth 30
$preview=Invoke-RestMethod "$base/api/studio/preview" -Method Post -Headers $headers -ContentType application/json -Body $body
if($preview.colors.Count -ne ($full.rgb.devices|Measure-Object leds -Sum).Sum){throw 'Compact preview omitted LEDs.'}
$client=[Net.Http.HttpClient]::new([Net.Http.HttpClientHandler]::new())
try{
 $request=[Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Get,"$base/api/state?view=overview")
 $request.Headers.TryAddWithoutValidation('Authorization',$headers.Authorization)|Out-Null
 $request.Headers.TryAddWithoutValidation('Accept-Encoding','gzip')|Out-Null
 $response=$client.Send($request);$response.EnsureSuccessStatusCode()|Out-Null
 if(-not ($response.Content.Headers.ContentEncoding -contains 'gzip')){throw 'Dashboard compression is not active.'}
 $asset=$client.GetAsync("$base/ui.js?v=1.5.1").GetAwaiter().GetResult()
 if($asset.Headers.CacheControl.ToString() -notmatch 'immutable'){throw 'Versioned asset cache policy is missing.'}
}finally{$client.Dispose()}
Write-Output "PASS: 1.5.1 summary/full sensor views, cooling sources, history deltas, 14 effects, compact LED preview, compression, and asset caching. No hardware changes applied."

