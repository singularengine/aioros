#!/usr/bin/env bash
# Installs the .NET SDK pinned in global.json, and the ASP.NET Core runtimes of the earlier .NET the framework also
# targets (global.json's aioros.runtimes), into .dotnet/, where global.json's sdk.paths finds them first.
# DOTNET_INSTALL_DIR installs them elsewhere instead, such as the dotnet folder of a CI image.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
target="${DOTNET_INSTALL_DIR:-$root/.dotnet}"
version="$(sed -n 's/^ *"version": *"\([^"]*\)".*/\1/p' "$root/global.json" | head -1)"
runtimes="$(sed -n '/"runtimes"/,/]/p' "$root/global.json" | grep -o '"[0-9][^"]*"' | tr -d '"')"
script="$(mktemp)"
trap 'rm -f "$script"' EXIT
curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$script"
bash "$script" --version "$version" --install-dir "$target" --no-path
for runtime in $runtimes; do
  bash "$script" --runtime aspnetcore --version "$runtime" --install-dir "$target" --no-path
done
