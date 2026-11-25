#!/usr/bin/env bash
# Compile-checks the WinUI 3 app from WSL using a Windows .NET SDK, without leaving the
# workspace. This validates C# + XAML compilation only.
#
# Not covered here: the self-contained publish (Windows App SDK merges manifests with
# mt.exe, a native tool that cannot run from \\wsl.localhost). Run scripts/build-windows.ps1
# on a real Windows disk for the shipping build.
#
# Prerequisite (one-off, no admin):
#   https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.404/dotnet-sdk-10.0.404-win-x64.zip
#   extracted to <workspace>/.tools/win-dotnet
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
tools_root="$(cd "${repo_root}/.." && pwd)/.tools"
win_dotnet="${tools_root}/win-dotnet/dotnet.exe"

if [ ! -x "${win_dotnet}" ]; then
    echo "Windows .NET SDK not found at ${win_dotnet}" >&2
    echo "Download dotnet-sdk-*-win-x64.zip and extract it there, then retry." >&2
    exit 2
fi

# The WinUI XAML compiler asks for lowercase 'genxbf.dll'. NTFS is case-insensitive but the
# WSL 9p share is not, so provide a real lowercase copy for the cross-filesystem build.
xbf_dir="${tools_root}/nuget/microsoft.windowsappsdk.winui/2.7.0/tools/x64"
if [ -f "${xbf_dir}/GenXbf.dll" ] && [ ! -f "${xbf_dir}/genxbf.dll" ]; then
    cp "${xbf_dir}/GenXbf.dll" "${xbf_dir}/genxbf.dll"
fi

win_repo="$(wslpath -w "${repo_root}")"
win_dotnet_path="$(wslpath -w "${win_dotnet}")"
win_nuget="$(wslpath -w "${tools_root}/nuget")"
win_cli_home="$(wslpath -w "${tools_root}/win-cli")"

echo "Compile-checking WinUI app via Windows .NET SDK..."
cmd.exe /c "pushd ${win_repo} && set DOTNET_CLI_HOME=${win_cli_home} && set NUGET_PACKAGES=${win_nuget} && set DOTNET_NOLOGO=1 && set DOTNET_CLI_TELEMETRY_OPTOUT=1 && ${win_dotnet_path} build src\\VibranceStudio.App\\VibranceStudio.App.csproj -v m -p:WindowsAppSDKSelfContained=false -p:SelfContained=false"

echo
echo "Compile check finished. For the real self-contained publish run on Windows:"
echo "  .\\scripts\\build-windows.ps1 -Configuration Release -Publish"
