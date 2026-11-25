#!/usr/bin/env bash
# Installs the .NET 10 SDK into the workspace-local .tools folder (no root required).
# Usage:  scripts/install-wsl-sdk.sh
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
tools_dir="${repo_root}/../.tools"
install_dir="${tools_dir}/dotnet"

mkdir -p "${tools_dir}"
if [ ! -x "${tools_dir}/dotnet-install.sh" ]; then
    curl -sSL https://dot.net/v1/dotnet-install.sh -o "${tools_dir}/dotnet-install.sh"
    chmod +x "${tools_dir}/dotnet-install.sh"
fi

"${tools_dir}/dotnet-install.sh" --channel 10.0 --install-dir "${install_dir}" --no-path --verbose

echo
echo "Installed: $("${install_dir}/dotnet" --version)"
echo "Source scripts/dev-env.sh before building in WSL."
echo
echo "Note: if libicu is missing (common in minimal containers), the CLI needs:"
echo "  export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1"
