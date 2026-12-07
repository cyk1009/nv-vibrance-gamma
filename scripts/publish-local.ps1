<#
.SYNOPSIS
  Builds the self-contained NV数字亮丽+伽马值调整 package entirely on a local Windows disk.

.DESCRIPTION
  WinUI's manifest merge uses mt.exe, which cannot run from \\wsl.localhost. This script
  copies the source tree and the Windows .NET SDK to a local folder, then publishes.

  Both -RepoSource and -SdkSource are required so this script carries no machine-specific
  paths. Typical WSL invocation from Windows PowerShell:

    .\scripts\publish-local.ps1 `
        -RepoSource '\\wsl.localhost\Ubuntu\home\<you>\nv-vibrance-gamma' `
        -SdkSource  '\\wsl.localhost\Ubuntu\home\<you>\.tools\win-dotnet'

.PARAMETER WorkDir
  Local scratch directory. Defaults to %USERPROFILE%\nv-vibrance-gamma-build.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoSource,

    [Parameter(Mandatory = $true)]
    [string]$SdkSource,

    [string]$WorkDir = (Join-Path $env:USERPROFILE 'nv-vibrance-gamma-build'),

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $RepoSource)) {
    throw "RepoSource does not exist: $RepoSource"
}

if (-not (Test-Path (Join-Path $SdkSource 'dotnet.exe'))) {
    throw "SdkSource does not contain dotnet.exe: $SdkSource"
}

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

$project = Join-Path $src 'src\NvVibranceGamma.App\NvVibranceGamma.App.csproj'
Write-Host "Publishing $project ..."
& (Join-Path $dotnet 'dotnet.exe') publish $project `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -o $dist
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }

$exe = Join-Path $dist 'NvVibranceGamma.exe'
if (-not (Test-Path $exe)) { throw "publish finished but $exe is missing" }

$zip = Join-Path $WorkDir "NvVibranceGamma-$Configuration-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $dist '*') -DestinationPath $zip

Write-Host ''
Write-Host "Published: $exe" -ForegroundColor Green
Write-Host "Archive:   $zip" -ForegroundColor Green
Write-Host ("Size:      {0:N0} MB" -f ((Get-ChildItem $dist -Recurse | Measure-Object Length -Sum).Sum / 1MB))
