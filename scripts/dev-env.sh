# Environment for building/testing the non-UI parts of the solution inside WSL.
# Usage:  source scripts/dev-env.sh
#
# The SDK is installed into the workspace-local .tools directory by
# scripts/install-wsl-sdk.sh so nothing is written outside the workspace.

_script_dir="$(cd "$(dirname "${BASH_SOURCE[0]:-$0}")" && pwd)"
repo_root="$(cd "${_script_dir}/.." && pwd)"
tools_dir="$(cd "${repo_root}/.." && pwd)/.tools"

export DOTNET_ROOT="${tools_dir}/dotnet"
export PATH="${DOTNET_ROOT}:${PATH}"
export DOTNET_CLI_HOME="${tools_dir}/cli"
export NUGET_PACKAGES="${tools_dir}/nuget"
export DOTNET_NOLOGO=1
export DOTNET_CLI_TELEMETRY_OPTOUT=1

# WSL images without libicu need invariant globalization for the CLI to start.
if ! ldconfig -p 2>/dev/null | grep -q libicu; then
    export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
fi

cd "${repo_root}" || return 0
