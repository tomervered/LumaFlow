param([string]$Destination)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools/Installer.Common.ps1')
$manifest = Get-LumaFlowPackage (Join-Path $PSScriptRoot 'app')
if (-not $Destination) { $Destination = Join-Path (Split-Path $PSScriptRoot) ("LumaFlow-" + $manifest.version + '-Windows-x64.zip') }
$Destination = [IO.Path]::GetFullPath($Destination)
Add-Type -AssemblyName System.IO.Compression
$stream = [IO.File]::Open($Destination, [IO.FileMode]::Create)
$zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
$roots = @('app','src','tests','tools','licenses','vendor','docs','.github')
$rootFiles = @('README.md','LICENSE','THIRD-PARTY-NOTICES.md','Build.ps1','Package.ps1','Setup.ps1','SETUP.cmd','Start.ps1','START.cmd','Stop.ps1','STOP.cmd','Update-App.ps1','UPDATE-APP.cmd','Update-Interface.ps1','UPDATE-INTERFACE.cmd','Remove-Startup.ps1','REMOVE-STARTUP.cmd','Uninstall.ps1','UNINSTALL.cmd','global.json','.editorconfig','SECURITY.md','CONTRIBUTING.md')
try {
    foreach ($file in Get-ChildItem -LiteralPath $PSScriptRoot -File -Recurse -Force) {
        $relative = $file.FullName.Substring($PSScriptRoot.Length + 1).Replace('\','/')
        if ($relative -match '(^|/)(bin|obj|node_modules|\.git|\.scratch[^/]*)(/|$)|(^|/)settings\.json$|result\.txt$|\.log$|\.pdb$') { continue }
        if ($relative -eq 'tools/build-retro-interface.mjs') { continue }
        $first = $relative.Split('/')[0]
        if ($first -notin $roots -and $relative -notin $rootFiles) { continue }
        $entry = $zip.CreateEntry('LumaFlow/' + $relative, [IO.Compression.CompressionLevel]::Optimal)
        $output = $entry.Open(); $input = [IO.File]::OpenRead($file.FullName)
        try { $input.CopyTo($output) } finally { $input.Dispose(); $output.Dispose() }
    }
} finally { $zip.Dispose(); $stream.Dispose() }
$hash = (Get-FileHash -LiteralPath $Destination -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $([IO.Path]::GetFileName($Destination))" | Set-Content -LiteralPath ($Destination + '.sha256')
Get-Item -LiteralPath $Destination | Select-Object Name,Length
