#!/usr/bin/env bash
# Runs the off-plan crawl (run.sh) on two commits, one app at a time and the two commits back to back, so the host's
# other work weighs on both alike, then summarizes both (summary.py).
# usage: bench/offplan/compare.sh <base-ref> <head-ref> [base-name] [head-name]
# Env: as run.sh (APPS, OUT, PORT, PAGES).
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd); root=$(cd "$here/../.." && pwd)
base=$1; head=$2; base_name=${3:-base}; head_name=${4:-head}
out=${OUT:-$root/artifacts/offplan}
for project in ${APPS:-Gallery/Gallery Lumen/Lumen AdvancedToDoList/AdvancedToDoList Showcase/Showcase ControlCatalog/ControlCatalog Kartova/Kartova ReactiveRouting/ReactiveRouting}; do
  APPS=$project "$here/run.sh" "$base" "$base_name"
  APPS=$project "$here/run.sh" "$head" "$head_name"
done
python3 -I "$here/summary.py" "$out/$base_name" "$out/$head_name"
