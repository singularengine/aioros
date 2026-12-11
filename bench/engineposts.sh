#!/usr/bin/env bash
# What a post the precompiled plan cannot answer costs on the engine: publishes the Gallery with the phase timer
# (engine-posts/profile.patch, applied for the build and taken out again), precompiles its plans, then posts every form
# variant of up to 60 pages ROUNDS times (engine-posts/drive.py) and prints the median of each phase over the engine's
# posts. KEEP=1 keeps every page the engine mounted instead of releasing it, and HEAP=1 compares a heap dump of the
# kept pages with one of the released (needs dotnet-dump), for what a kept page holds.
# Env: ROUNDS (3), PORT (5661), KEEP, HEAP. Extra arguments are environment assignments for the server.
# The precompile reports the Gallery page it cannot plan and exits with 1; its plans file is written all the same.
# Output: results/engine-posts/<label>/profile.tsv and the medians on stdout.
set -euo pipefail
cd "$(dirname "$0")"
label=${1:-run}; shift || true
root=$(git rev-parse --show-toplevel)
out=$PWD/results/engine-posts/$label; pub=$PWD/results/engine-posts/publish
rm -rf "$out"; mkdir -p "$out"
git -C "$root" apply bench/engine-posts/profile.patch
trap 'git -C "$root" apply -R bench/engine-posts/profile.patch' EXIT
rm -rf "$pub"
dotnet publish "$root/samples/Gallery/Gallery/Gallery.csproj" -c Release -o "$pub" -p:RunAnalyzers=false -p:TreatWarningsAsErrors=false > "$out/publish.log"
git -C "$root" apply -R bench/engine-posts/profile.patch
trap - EXIT
(cd "$pub" && ASPNETCORE_ENVIRONMENT=Production dotnet Gallery.dll --precompile=aioros.plans.json > "$out/precompile.log" 2>&1 || true)
serve() {
  local port=$1 log=$2; shift 2
  (cd "$pub" && exec env "$@" ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS=http://127.0.0.1:$port AIOROS_PROFILE_LOG=$log dotnet Gallery.dll > "$log.server" 2>&1) &
  pid=$!
  until curl -sf -o /dev/null "http://127.0.0.1:$port/"; do sleep 1; done
}
port=${PORT:-5661}
serve "$port" "$out/profile.tsv" AIOROS_KEEP_PAGES="${KEEP:-0}" "$@"
grep VmRSS /proc/$pid/status | sed 's/^/start /' > "$out/memory.txt"
for round in $(seq 1 "${ROUNDS:-3}"); do python3 -I engine-posts/drive.py "http://127.0.0.1:$port" 60 > "$out/drive.json" 2>> "$out/drive.log"; done
grep -E 'VmRSS|VmHWM' /proc/$pid/status | sed 's/^/end /' >> "$out/memory.txt"
kill $pid; wait $pid 2>/dev/null || true
python3 -I engine-posts/summary.py "$out/profile.tsv"; cat "$out/memory.txt"
if [ -n "${HEAP:-}" ]; then
  for keep in 0 1; do
    serve "$port" "$out/heap$keep.tsv" AIOROS_KEEP_PAGES=$keep "$@"
    python3 -I engine-posts/drive.py "http://127.0.0.1:$port" 60 > /dev/null 2>&1
    dotnet-dump collect -p $pid -o "$out/heap$keep.dmp" --type Heap > /dev/null
    kill $pid; wait $pid 2>/dev/null || true
    dotnet-dump analyze "$out/heap$keep.dmp" -c "dumpheap -stat" -c exit > "$out/heap$keep.txt"
    rm "$out/heap$keep.dmp"
  done
  python3 -I engine-posts/heap.py "$out/heap0.txt" "$out/heap1.txt" "$(wc -l < "$out/heap1.tsv")"
fi
