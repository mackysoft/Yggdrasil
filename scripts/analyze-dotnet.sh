#!/usr/bin/env bash
set -euo pipefail

repository_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
report_path="$repository_root/.dotmet/local/analysis.json"
cd "$repository_root"
rm -f -- "$report_path"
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
