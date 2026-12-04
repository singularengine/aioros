#!/usr/bin/env bash
# Runs both page generators (ENGINE-327, ENGINE-331) over COUNT seeds from SEED, BATCH seeds to a test process so no
# run holds every generated page at once, and gathers their reports and findings into generated-hand.txt(.json) and
# generated-meta.txt(.json) for eng/file-generator-issues.py; generated-status holds the first failing exit code.
set -u
count="${COUNT:-300}"
batch="${BATCH:-50}"
seed="${SEED:-$(( $(date -u +%s) / 86400 * count ))}"
root="$(cd "$(dirname "$0")/.." && pwd)"
parts="$root/generated-parts"
rm -rf "$parts" "$root"/generated-*.txt "$root"/generated-*.txt.json
mkdir -p "$parts"
echo "seeds $seed to $(( seed + count - 1 )), $batch to a run"
status=0
for (( start = seed; start < seed + count; start += batch )); do
  size=$(( seed + count - start < batch ? seed + count - start : batch ))
  FUZZ_SEED="$start" FUZZ_COUNT="$size" FUZZ_OUT="$parts/hand-$start.txt" \
  META_SEED="$start" META_COUNT="$size" META_OUT="$parts/meta-$start.txt" \
    dotnet test --project "$root/tests/Aioros.Avalonia.Tests" -c Release --no-build -- \
      --filter-trait "AC=ENGINE-327" --filter-trait "AC=ENGINE-331"
  code=$?
  echo "seeds $start to $(( start + size - 1 )): exit $code"
  [ "$status" = 0 ] && status="$code"
done
echo "$status" > "$root/generated-status"
python3 -I - "$parts" "$root" <<'EOF'
import json
import sys
from pathlib import Path

parts, root = Path(sys.argv[1]), Path(sys.argv[2])
for kind in ("hand", "meta"):
    reports = sorted(parts.glob(f"{kind}-*.txt"), key=lambda path: int(path.stem.split("-")[1]))
    (root / f"generated-{kind}.txt").write_text("\n".join(path.read_text() for path in reports))
    findings, seen = [], set()
    for path in reports:
        found = path.with_name(path.name + ".json")
        for finding in json.loads(found.read_text()) if found.exists() else []:
            if finding["page"] not in seen:
                seen.add(finding["page"])
                findings.append(finding)
    (root / f"generated-{kind}.txt.json").write_text(json.dumps(findings))
    print(f"{kind}: {len(reports)} run(s), {len(findings)} finding(s)")
EOF
cat "$root"/generated-hand.txt "$root"/generated-meta.txt 2> /dev/null || true
exit 0
