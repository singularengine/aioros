#!/usr/bin/env bash
# The off-plan crawl (docs/benchmarks.md, "Off-plan posts"): publishes the samples of a commit in Release, precompiles
# their plans, serves each in Production with the off-plan log on (AIOROS_OFFPLAN_LOG, where the commit has it), waits
# for the warm-up to finish (and for the page the engine renders when the plans run converters, ENGINE-488), then crawls it with drive.py: every page it links to, one post per input and per button.
# A page the precompilation cannot plan is reported and served by the engine, as in production.
# Each app leaves offplan.tsv (the server's line per request: path, method, plan or engine, reason, ms, status),
# drive.json (the client's timing of every request), mem.txt (peak and final RSS) and server.log under OUT/<name>/<App>.
# usage: bench/offplan/run.sh <ref> <name> [ENV=VALUE ...]   the ENV pairs are passed to every app's server
# Env: APPS (the seven samples), OUT (artifacts/offplan), PORT (5660, one more per app), PAGES (60).
set -euo pipefail
ref=$1; name=$2; shift 2
here=$(cd "$(dirname "$0")" && pwd); root=$(cd "$here/../.." && pwd)
out=${OUT:-$root/artifacts/offplan}/$name
tree=$out/tree
port=${PORT:-5660}
apps=${APPS:-Gallery/Gallery Lumen/Lumen AdvancedToDoList/AdvancedToDoList Showcase/Showcase ControlCatalog/ControlCatalog Kartova/Kartova ReactiveRouting/ReactiveRouting}

if [[ ! -d $tree ]]; then
  commit=$(git -C "$root" rev-parse --verify "$ref^{commit}")
  mkdir -p "$tree.part"
  git -C "$root" archive "$commit" | tar -x -C "$tree.part"
  (cd "$tree.part" && eng/install-scripts.sh > /dev/null)
  mv "$tree.part" "$tree"
  echo "$ref $commit" > "$out/commit.txt"
fi

for project in $apps; do
  app=$(basename "$project"); dir=$out/$app; mkdir -p "$dir"
  if [[ ! -f $dir/publish/aioros.plans.json ]]; then
    dotnet publish "$tree/samples/$project/$app.csproj" -c Release -o "$dir/publish" -v q -nologo > "$dir/publish.log" 2>&1
    (cd "$dir/publish" && ASPNETCORE_ENVIRONMENT=Production dotnet "$app.dll" --precompile=aioros.plans.json > "$dir/precompile.log" 2>&1) \
      || echo "$name $app: a page has no plan (precompile.log); the engine answers it"
  fi
  rm -f "$dir/offplan.tsv" "$dir/server.log"
  (cd "$dir/publish" && exec env "$@" ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS="http://127.0.0.1:$port" \
    Logging__LogLevel__Default=Warning Logging__LogLevel__Aioros=Information AIOROS_OFFPLAN_LOG="$dir/offplan.tsv" \
    dotnet "$app.dll" > "$dir/server.log" 2>&1) &
  server=$!
  grep -m1 -q "Warm-up finished" < <(timeout 300 tail --pid="$server" -n +1 -F "$dir/server.log" 2> /dev/null) || { echo "$name $app: no warm-up line"; kill "$server"; wait "$server" 2> /dev/null || true; continue; }
  if grep -qE '"k":"(convert|multi)"' "$dir/publish/aioros.plans.json" 2> /dev/null \
    && LC_ALL=C grep -qaP 'C\x00o\x00n\x00v\x00e\x00r\x00t\x00e\x00r\x00P\x00a\x00g\x00e' "$dir/publish/Aioros.Targets.Ssr.dll"; then
    grep -m1 -qE "rendered .* after it started|could not render a page" < <(timeout 300 tail --pid="$server" -n +1 -F "$dir/server.log" 2> /dev/null) || echo "$name $app: no converter page render line"
  fi
  python3 -I "$here/drive.py" "http://127.0.0.1:$port" "${PAGES:-60}" > "$dir/drive.json" 2> "$dir/drive.log"
  grep -E "VmHWM|VmRSS" "/proc/$server/status" > "$dir/mem.txt"
  kill "$server"; wait "$server" 2> /dev/null || true
  echo "$name $app: load $(cut -d' ' -f1 /proc/loadavg), $(python3 -c 'import json,sys; d=json.load(open(sys.argv[1])); print(d["pages"], "pages", dict(d["stats"]))' "$dir/drive.json")"
  port=$((port + 1))
done
