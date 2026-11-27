param([Parameter(Mandatory)][string]$AppDirectory)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($AppDirectory)
[xml]$project = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../src/LumaFlow.csproj')
$version = [string]$project.Project.PropertyGroup.Version
$files = Get-ChildItem -LiteralPath $root -File -Recurse | Where-Object Name -ne 'package-manifest.json' | ForEach-Object {
    @{ path = $_.FullName.Substring($root.Length + 1).Replace('\','/'); sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }
}
@{ schema = 1; version = $version; platform = 'win-x64'; files = @($files) } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $root 'package-manifest.json') -Encoding UTF8
