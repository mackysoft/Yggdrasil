#!/usr/bin/env bash
set -euo pipefail

repository_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
if [[ $# -lt 1 ]]; then
  printf 'Usage: %s <format|verify> [dotnet format options]\n' "$0" >&2
  exit 2
fi

mode="$1"
shift
case "$mode" in
  format) dotnet format "$repository_root/MackySoft.Yggdrasil.slnx" "$@" ;;
  verify) dotnet format "$repository_root/MackySoft.Yggdrasil.slnx" --verify-no-changes "$@" ;;
  *) printf 'Unknown mode: %s\n' "$mode" >&2; exit 2 ;;
esac
