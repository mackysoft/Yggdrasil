#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 1 || ! -d "$1" ]]; then
  printf 'Usage: %s <package-directory>\n' "$0" >&2
  exit 2
fi
package_directory="$(cd -- "$1" && pwd -P)"
repository_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
package_version="$(dotnet msbuild "$repository_root/src/MackySoft.Yggdrasil/MackySoft.Yggdrasil.csproj" -nologo -getProperty:PackageVersion)"
repository_commit="$(git -C "$repository_root" rev-parse --verify HEAD 2>/dev/null || true)"
python3 "$repository_root/scripts/verify-package-contents.py" "$package_directory" "$package_version" "$repository_commit"

temporary_root="$(mktemp -d "${TMPDIR:-/tmp}/yggdrasil-consumer.XXXXXX")"
trap 'rm -rf -- "$temporary_root"' EXIT
consumer_directory="$temporary_root/consumer"
mkdir -p "$consumer_directory"
cp "$repository_root/scripts/package-smoke/PackageSmoke.csproj" "$consumer_directory/"
cp "$repository_root/scripts/package-smoke/Program.cs" "$consumer_directory/"
cp "$repository_root/.editorconfig" "$temporary_root/.editorconfig"

python3 - "$package_directory" "$temporary_root/NuGet.config" <<'PY'
import sys
import xml.etree.ElementTree as ET

configuration = ET.Element("configuration")
sources = ET.SubElement(configuration, "packageSources")
ET.SubElement(sources, "clear")
ET.SubElement(sources, "add", key="local", value=sys.argv[1])
ET.SubElement(sources, "add", key="nuget.org", value="https://api.nuget.org/v3/index.json")
mapping = ET.SubElement(configuration, "packageSourceMapping")
local = ET.SubElement(mapping, "packageSource", key="local")
ET.SubElement(local, "package", pattern="MackySoft.Yggdrasil*")
public = ET.SubElement(mapping, "packageSource", key="nuget.org")
ET.SubElement(public, "package", pattern="*")
ET.ElementTree(configuration).write(sys.argv[2], encoding="utf-8", xml_declaration=True)
PY

export NUGET_PACKAGES="$temporary_root/packages"
export NUGET_HTTP_CACHE_PATH="$temporary_root/http-cache"
export NUGET_PLUGINS_CACHE_PATH="$temporary_root/plugins-cache"
export DOTNET_CLI_HOME="$temporary_root/dotnet-home"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
export DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
export YggdrasilPackageVersion="$package_version"

dotnet restore "$consumer_directory/PackageSmoke.csproj" --configfile "$temporary_root/NuGet.config" --no-cache --nologo
dotnet format "$consumer_directory/PackageSmoke.csproj" --no-restore --verify-no-changes
dotnet run --project "$consumer_directory/PackageSmoke.csproj" --configuration Release --no-restore
printf 'packages: verified %s\n' "$package_version"
