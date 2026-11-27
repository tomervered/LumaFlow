$ErrorActionPreference = 'Stop'
$base = 'http://localhost:5278'
$auth = Invoke-RestMethod "$base/api/bootstrap"
$headers = @{Authorization="Bearer $($auth.token)"}
$studio = Invoke-RestMethod "$base/api/studio" -Headers $headers
$state = Invoke-RestMethod "$base/api/state" -Headers $headers
$total = ($state.rgb.devices | Measure-Object leds -Sum).Sum
if ($studio.effects.Count -ne 14 -or $studio.presets.Count -ne 12) { throw 'Missing effects/presets.' }
foreach ($preset in $studio.presets) {
    $body = @{scene=$preset.scene;layout=$studio.layout;time=5} | ConvertTo-Json -Depth 30
    $preview = Invoke-RestMethod "$base/api/studio/preview" -Method Post -Headers $headers -ContentType application/json -Body $body
    if (-not $preview.previewOnly -or $preview.points.Count -ne $total) { throw "Incorrect preview: $($preset.name)" }
}
$bundle = Invoke-RestMethod "$base/api/studio/export" -Headers $headers
if ($bundle.version -ne 1 -or -not $bundle.scene) { throw 'Invalid scene export.' }
$invalid = @{scene=$studio.scene;layout=@{groups=@($studio.layout.groups[0],$studio.layout.groups[0])};time=0} | ConvertTo-Json -Depth 30
$response = Invoke-WebRequest "$base/api/studio/preview" -Method Post -Headers $headers -ContentType application/json -Body $invalid -SkipHttpErrorCheck
if ($response.StatusCode -ne 400) { throw 'Duplicate mapping accepted.' }
$response = Invoke-WebRequest "$base/api/studio" -SkipHttpErrorCheck
if ($response.StatusCode -ne 401) { throw 'Studio bypasses pairing.' }
Write-Output "PASS: 12 live API software previews cover $total LEDs; export, invalid mapping and authentication verified. No scene applied or hardware controls changed."
