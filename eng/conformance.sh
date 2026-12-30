#!/usr/bin/env bash
# Runs the conformance matrix: renders every case on headless Avalonia and in Chromium and compares them element by
# element (tests/Aioros.Avalonia.Tests/Conformance). Without options it runs the gate CI runs; the report goes to
# artifacts/conformance (conformance.md, conformance.json, minimal.json, open.json).
#   eng/conformance.sh                      the gate: one row per value, and the past findings
#   eng/conformance.sh --full               the pairwise matrix, each failure minimized (a few minutes)
#   eng/conformance.sh --update             the gate, then its divergences recorded as the open ones (open.json)
#   eng/conformance.sh --cases file.json    explicit cases (minimal.json from a run, or your own)
#   CONTROLS=Button,TextBox eng/conformance.sh --full   only these controls
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
out="${OUT:-$root/artifacts/conformance}"
update=0
env=()
while [[ $# -gt 0 ]]; do
  case "$1" in
    --full) env+=(AIOROS_CONFORMANCE=full AIOROS_CONFORMANCE_MINIMIZE=1) ;;
    --update) update=1 ;;
    --cases) env+=("AIOROS_CONFORMANCE_CASES=$(realpath "$2")"); shift ;;
    *) echo "unknown option $1" >&2; exit 2 ;;
  esac
  shift
done
[[ -n "${CONTROLS:-}" ]] && env+=("AIOROS_CONFORMANCE_CONTROLS=$CONTROLS")
export PATH="$root/.dotnet:$PATH"
dotnet build "$root/tests/Aioros.Avalonia.Tests" -v quiet -nologo
status=0
env "${env[@]}" AIOROS_CONFORMANCE_OUT="$out" dotnet test --project "$root/tests/Aioros.Avalonia.Tests" --no-build -- --filter-trait "AC=CONFORMANCE-01" || status=$?
if [[ $update == 1 ]]; then
  cp "$out/open.json" "$root/tests/Aioros.Avalonia.Tests/Conformance/open.json"
  echo "recorded $(grep -c '|' "$out/open.json") open divergences"
  status=0
fi
sed -n '1,4p' "$out/conformance.md"
echo "report: $out/conformance.md"
exit $status
