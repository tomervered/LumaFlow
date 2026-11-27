$ErrorActionPreference = 'Stop'

function Get-LumaFlowPackage([string]$Directory) {
    $root = [IO.Path]::GetFullPath($Directory).TrimEnd('\')
    $manifest = Get-Content -LiteralPath (Join-Path $root 'package-manifest.json') -Raw | ConvertFrom-Json
    if ($manifest.schema -ne 1 -or $manifest.platform -ne 'win-x64' -or -not $manifest.files) { throw 'Unsupported or incomplete package manifest.' }
    foreach ($entry in $manifest.files) {
        $file = [IO.Path]::GetFullPath((Join-Path $root $entry.path))
        if (-not $file.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid package path.' }
        if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $entry.sha256) { throw "Package integrity check failed: $($entry.path)" }
    }
    if (-not ($manifest.files.path -contains 'LumaFlow.exe')) { throw 'Package executable is missing.' }
    return $manifest
}

function Assert-LumaFlowAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    if (-not ([Security.Principal.WindowsPrincipal]$identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Approve the Windows administrator prompt.' }
    $sessionId = (Get-Process -Id $PID).SessionId
    $desktop = Get-CimInstance Win32_Process -Filter "Name='explorer.exe' AND SessionId=$sessionId" | Select-Object -First 1
    if (-not $desktop) { throw 'Install from an interactive Windows desktop session.' }
    $owner = Invoke-CimMethod -InputObject $desktop -MethodName GetOwnerSid
    if ($owner.Sid -ne $identity.User.Value) { throw 'Installation using a different administrator account is not supported. Sign into the intended administrator account to avoid configuring another user profile.' }
}

function Get-LumaFlowPort {
    $record = Join-Path $env:LOCALAPPDATA 'LumaFlow/installation.json'
    if (Test-Path -LiteralPath $record) {
        $port = (Get-Content -LiteralPath $record -Raw | ConvertFrom-Json).port
        if ($port -ge 1024 -and $port -le 65535) { return [int]$port }
    }
    return 5278
}

function Stop-LumaFlow([int]$Port) {
    $listener = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $listener) { return }
    $base = "http://127.0.0.1:$Port"
    if ((Invoke-RestMethod "$base/health" -TimeoutSec 3).app -ne 'LumaFlow') { throw "Port $Port belongs to another app." }
    $auth = Invoke-RestMethod "$base/api/bootstrap" -TimeoutSec 3
    Invoke-RestMethod "$base/api/shutdown" -Method Post -Headers @{Authorization = "Bearer $($auth.token)"} -TimeoutSec 5 | Out-Null
    if (Get-Process -Id $listener.OwningProcess -ErrorAction SilentlyContinue) { Wait-Process -Id $listener.OwningProcess -Timeout 30 -ErrorAction Stop }
}

function Copy-LumaFlowFiles([string]$Source,[string]$Destination,[string[]]$Files) {
    foreach ($relative in $Files) {
        $target = Join-Path $Destination $relative
        New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
        for ($attempt = 0; ; $attempt++) {
            try { Copy-Item -LiteralPath (Join-Path $Source $relative) -Destination $target -Force; break }
            catch [System.IO.IOException] { if ($attempt -ge 20) { throw }; Start-Sleep -Milliseconds 500 }
        }
    }
}

function Wait-LumaFlow([int]$Port,[string]$Version) {
    for ($attempt = 0; $attempt -lt 45; $attempt++) {
        try { $health = Invoke-RestMethod "http://127.0.0.1:$Port/health" -TimeoutSec 1; if ($health.app -eq 'LumaFlow' -and $health.version -eq $Version) { return } } catch {}
        Start-Sleep -Milliseconds 500
    }
    throw "LumaFlow $Version did not become ready on port $Port."
}
