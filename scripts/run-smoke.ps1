<#
.SYNOPSIS
  Builds and runs the Vibrance Studio hardware self-check console on Windows.

.EXAMPLE
  .\scripts\run-smoke.ps1

.EXAMPLE
  .\scripts\run-smoke.ps1 --list-displays
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'tools\VibranceStudio.SmokeTest\VibranceStudio.SmokeTest.csproj'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'Install the .NET 10 SDK first: winget install --id Microsoft.DotNet.SDK.10 --exact'
}

& dotnet run --project $project -c $Configuration -- $args
exit $LASTEXITCODE
