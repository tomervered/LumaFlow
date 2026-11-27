param([string]$PackageManager='pnpm')
$ErrorActionPreference='Stop'
$stage=Join-Path $PSScriptRoot '.build-stage'
dotnet publish (Join-Path $PSScriptRoot 'src/LumaFlow.csproj') -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o $stage
if($LASTEXITCODE -ne 0){throw 'Publish failed.'}
Push-Location (Join-Path $PSScriptRoot 'tools')
try{
    # A flat dependency layout avoids Windows executable-path limits in long extraction folders.
    # CI permits pnpm to replace an older nested layout without an interactive prompt.
    $previousCi=$env:CI
    try{$env:CI='true'; & $PackageManager install --frozen-lockfile --ignore-scripts --config.node-linker=hoisted;if($LASTEXITCODE -ne 0){throw 'Client tool install failed.'}}
    finally{$env:CI=$previousCi}
}finally{Pop-Location}
$stageWeb=Join-Path $stage 'wwwroot'
# Publish may leave the readable source assets; the deployable webroot contains only the bundle.
$rootPath=[IO.Path]::GetFullPath($stage)
if([IO.Path]::GetFullPath($stageWeb) -ne (Join-Path $rootPath 'wwwroot')){throw 'Unexpected webroot.'}
if(Test-Path -LiteralPath $stageWeb){Remove-Item -LiteralPath $stageWeb -Recurse -Force}
node (Join-Path $PSScriptRoot 'tools/build-client.mjs') $stageWeb
if($LASTEXITCODE -ne 0){throw 'Client bundling failed.'}
$appPath=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'app'))
if($appPath -ne (Join-Path ([IO.Path]::GetFullPath($PSScriptRoot)) 'app')){throw 'Unexpected app path.'}
if(Test-Path -LiteralPath $appPath){Remove-Item -LiteralPath $appPath -Recurse -Force}
Move-Item -LiteralPath $stage -Destination $appPath


& (Join-Path $PSScriptRoot 'tools/New-PackageManifest.ps1') -AppDirectory (Join-Path $PSScriptRoot 'app')
