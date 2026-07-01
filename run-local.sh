#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")"
DOTNET_CLI_HOME="$(pwd)/../.dotnet" /usr/local/share/dotnet/x64/dotnet run --launch-profile http
