#!/usr/bin/env bash
set -euo pipefail

repository_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
package_directory=""
if [[ $# -eq 2 && "$1" == '--package-output' ]]; then
  package_directory="$2"
elif [[ $# -ne 0 ]]; then
  printf 'Usage: %s [--package-output <directory>]\n' "$0" >&2
  exit 2
fi

temporary_root="$(mktemp -d "${TMPDIR:-/tmp}/yggdrasil-verify.XXXXXX")"
trap 'rm -rf -- "$temporary_root"' EXIT
if [[ -z "$package_directory" ]]; then
  package_directory="$temporary_root/packages"
fi
mkdir -p "$package_directory"
package_directory="$(cd -- "$package_directory" && pwd -P)"
if compgen -G "$package_directory/*.nupkg" >/dev/null; then
  printf 'Package output already contains .nupkg files: %s\n' "$package_directory" >&2
  exit 1
fi

cd "$repository_root"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
solution_path="$repository_root/MackySoft.Yggdrasil.slnx"
dotnet tool restore
dotnet restore "$solution_path"
bash scripts/code-quality.sh verify --no-restore
dotnet build "$solution_path" --configuration Release --no-restore --nologo
dotnet test "$solution_path" --configuration Release --no-build --no-restore --nologo
dotnet pack "$solution_path" --configuration Release --no-build --no-restore --output "$package_directory" --nologo
bash scripts/verify-packages.sh "$package_directory"
bash scripts/analyze-dotnet.sh
printf 'verify: passed\n'
