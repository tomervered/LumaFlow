param([Parameter(Mandatory=$true)][string]$InstallDirectory,[Parameter(Mandatory=$true)][string]$SourceDirectory)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath($InstallDirectory).TrimEnd('\')
$approved=[IO.Path]::GetFullPath((Join-Path $env:ProgramFiles 'LumaFlow')).TrimEnd('\')
if($root -ne $approved){throw 'Cleanup target must be the LumaFlow installation.'}
$prefix=$root+'\'
foreach($relative in Get-Content -LiteralPath (Join-Path $PSScriptRoot 'legacy-runtime-files.txt')){
    if([string]::IsNullOrWhiteSpace($relative)){continue}
    $target=[IO.Path]::GetFullPath((Join-Path $root $relative))
    if(-not $target.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)){throw 'Cleanup path escaped the installation.'}
    if(Test-Path -LiteralPath (Join-Path $SourceDirectory $relative)){continue}
    if(Test-Path -LiteralPath $target -PathType Leaf){if((Get-Item -LiteralPath $target).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Cleanup refuses links.'};Remove-Item -LiteralPath $target -Force}
}
# Remove empty directories left by the explicitly listed obsolete files.
Get-ChildItem -LiteralPath $root -Directory -Recurse | Sort-Object {$_.FullName.Length} -Descending | ForEach-Object {
    $target=[IO.Path]::GetFullPath($_.FullName)
    if(-not $target.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected directory.'}
    if(-not ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -and -not (Get-ChildItem -LiteralPath $target -Force | Select-Object -First 1)){Remove-Item -LiteralPath $target}
}
