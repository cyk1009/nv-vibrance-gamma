<#
.SYNOPSIS
  Builds the self-contained Vibrance Studio package entirely on the local Windows disk.

.DESCRIPTION
  WinUI's manifest merge uses mt.exe, which cannot run from \\wsl.localhost. This script
  copies the source tree and the Windows .NET SDK to a local folder, then publishes.

.PARAMETER WorkDir
  Local scratch directory (default C:\Tools\vibrance-studio-build).
#>
[CmdletBinding()]
param(
    [string]$WorkDir = 'C:\Tools\vibrance-studio-build',
    [string]$SdkSource = '\\wsl.localhost\Ubuntu\home\cyk\dsh\.tools\win-dotnet',
    [string]$RepoSource = '\\wsl.localhost\Ubuntu\home\cyk\dsh\vibrance-studio',
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'

$src = Join-Path $WorkDir 'src'
$dotnet = Join-Path $WorkDir 'dotnet'
$nuget = Join-Path $WorkDir 'nuget'
$cliHome = Join-Path $WorkDir 'cli-home'
$dist = Join-Path $WorkDir 'dist\win-x64'

Write-Host "Preparing $WorkDir ..."
New-Item -ItemType Directory -Force -Path $WorkDir | Out-Null

Write-Host 'Copying sources (excluding build output)...'
robocopy $RepoSource $src /MIR /XD bin obj .git dist /NFL /NDL /NJH /NJS /R:2 /W:1 | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy sources failed ($LASTEXITCODE)" }

if (-not (Test-Path (Join-Path $dotnet 'dotnet.exe'))) {
    Write-Host 'Copying the Windows .NET SDK...'
    robocopy $SdkSource $dotnet /MIR /NFL /NDL /NJH /NJS /R:2 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy SDK failed ($LASTEXITCODE)" }
}

New-Item -ItemType Directory -Force -Path $nuget, $cliHome | Out-Null

$env:DOTNET_CLI_HOME = $cliHome
$env:NUGET_PACKAGES = $nuget
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

$project = Join-Path $src 'src\VibranceStudio.App\VibranceStudio.App.csproj'
Write-Host "Publishing $project ..."
& (Join-Path $dotnet 'dotnet.exe') publish $project `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -o $dist
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }

$exe = Join-Path $dist 'VibranceStudio.exe'
if (-not (Test-Path $exe)) { throw "publish finished but $exe is missing" }

$zip = Join-Path $WorkDir "VibranceStudio-$Configuration-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $dist '*') -DestinationPath $zip

Write-Host ''
Write-Host "Published: $exe" -ForegroundColor Green
Write-Host "Archive:   $zip" -ForegroundColor Green
Write-Host ("Size:      {0:N0} MB" -f ((Get-ChildItem $dist -Recurse | Measure-Object Length -Sum).Sum / 1MB))
