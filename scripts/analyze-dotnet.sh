#!/usr/bin/env bash
set -euo pipefail

repository_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
report_path="$repository_root/.dotmet/local/analysis.json"
cd "$repository_root"
rm -f -- "$report_path"
# Dotmet needs the SDK analyzer settings in its snapshot when MessagePack generates code.
sdk_path="$(dotnet msbuild src/MackySoft.Yggdrasil.Persistence.MessagePack -nologo -getProperty:MSBuildSDKsPath | tr -d '\r')"
config_dir="$(mktemp -d "$repository_root/sdk-analysis.XXXXXX")"
trap 'rm -f -- "$config_dir"/analysislevel_*_default*.globalconfig; rmdir -- "$config_dir"' EXIT
if command -v cygpath >/dev/null 2>&1; then
  sdk_path="$(cygpath -u "$sdk_path")"
  config_dir="$(cygpath -m "$config_dir")"
fi
cp "$sdk_path/Microsoft.NET.Sdk/analyzers/build/config/"analysislevel_*_default*.globalconfig "$config_dir/"
export _GlobalAnalyzerConfigDir_MicrosoftCodeAnalysisNetAnalyzers="$config_dir"

analysis_exit_code=0
dotnet tool run dotmet analyze \
  --repositoryRoot "$repository_root" \
  --no-restore \
  --outputPath "$report_path" || analysis_exit_code=$?

if [[ ! -f "$report_path" ]]; then
  printf 'dotmet did not write an analysis report: %s\n' "$report_path" >&2
  exit 1
fi
if ! jq -e '
  .contractVersion == 1
  and .reportKind == "analysis"
  and .status == "ok"
  and (.verdict == "pass" or .verdict == "warn")
  and .analysisCompleteness == "full"
  and .execution.rulesCoverage.state == "full"
' "$report_path" >/dev/null; then
  analysis_exit_code=1
fi
jq '{status, verdict, analysisCompleteness, rulesCoverage: .execution.rulesCoverage.state,
  findings: (.findings | length), errors, partialFailures}' "$report_path"
exit "$analysis_exit_code"
