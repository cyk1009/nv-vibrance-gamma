<#
.SYNOPSIS
  Builds (and optionally publishes) NV数字亮丽+伽马值调整 on Windows.

.DESCRIPTION
  Requires the .NET 10 SDK:  winget install --id Microsoft.DotNet.SDK.10 --exact
  The WinUI 3 XAML compiler is Windows-only, so this script must run on Windows
  (PowerShell 7 or Windows PowerShell 5.1).

.EXAMPLE
  .\scripts\build-windows.ps1

.EXAMPLE
  .\scripts\build-windows.ps1 -Configuration Release -Publish
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [switch]$Publish,

    [switch]$NoRestore
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $root 'NvVibranceGamma.sln'
$appProject = Join-Path $root 'src\NvVibranceGamma.App\NvVibranceGamma.App.csproj'
$distDir = Join-Path $root 'dist\win-x64'

function Assert-LastExitCode([string]$step) {
    if ($LASTEXITCODE -ne 0) {
        throw "$step failed with exit code $LASTEXITCODE."
    }
}

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
    throw @'
The .NET SDK was not found on PATH.

Install it once with:
    winget install --id Microsoft.DotNet.SDK.10 --exact

Then open a new terminal (or restart the IDE) and re-run this script.
'@
}

$sdkVersion = (& dotnet --version).Trim()
if ($LASTEXITCODE -ne 0) { throw 'dotnet --version failed.' }
Write-Host "Using .NET SDK $sdkVersion" -ForegroundColor Cyan

if (-not $NoRestore) {
    Write-Host 'Restoring packages...' -ForegroundColor Cyan
    & dotnet restore $solution
    Assert-LastExitCode 'dotnet restore'
}if ($Publish) {
    Write-Host "Publishing self-contained WinUI 3 app to $distDir ..." -ForegroundColor Cyan
    if (Test-Path $distDir) { Remove-Item $distDir -Recurse -Force }
    & dotnet publish $appProject `
        -c $Configuration `
        -r win-x64 `
        --self-contained true `
        -p:WindowsPackageType=None `
        -o $distDir
    Assert-LastExitCode 'dotnet publish'

    $exe = Join-Path $distDir 'NvVibranceGamma.exe'
    if (-not (Test-Path $exe)) { throw "Publish finished but $exe is missing." }

    $zip = Join-Path $root "dist\NvVibranceGamma-$Configuration-win-x64.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Compress-Archive -Path (Join-Path $distDir '*') -DestinationPath $zip
    Write-Host "Published: $exe" -ForegroundColor Green
    Write-Host "Archive:   $zip" -ForegroundColor Green
}
else {
    Write-Host 'Building solution...' -ForegroundColor Cyan
    & dotnet build $solution -c $Configuration
    Assert-LastExitCode 'dotnet build'
    Write-Host 'Build succeeded.' -ForegroundColor Green
}

Write-Host ''
Write-Host 'Next:' -ForegroundColor Cyan
Write-Host '  .\scripts\run-smoke.ps1        # hardware self-check console'
Write-Host "  $distDir\NvVibranceGamma.exe    # run the app"
