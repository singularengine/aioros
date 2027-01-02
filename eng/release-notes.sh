#!/usr/bin/env bash
set -euo pipefail
version="${1:?usage: eng/release-notes.sh <version>}"
limit="${RELEASE_NOTES_LIMIT:-125000}"
root="$(cd "$(dirname "$0")/.." && pwd)"
notes="$(awk -v heading="## [$version]" '
  index($0, heading) == 1 { found = 1; next }
  found && /^## \[/ { exit }
  found && /^\[[^]]+\]: / { exit }
  found { print }
' "$root/CHANGELOG.md")"
if [ -z "$(printf '%s' "$notes" | tr -d '[:space:]')" ]; then
  echo "::error::CHANGELOG.md has no section for $version: rename [Unreleased] to [$version] - <date>" >&2
  exit 1
fi
notes="$(printf '%s\n' "$notes" | sed -e '/./,$!d' -e ':a' -e '/^\n*$/{$d;N;ba' -e '}')"
if [ "${#notes}" -le "$limit" ]; then
  printf '%s\n' "$notes"
  exit 0
fi
link="https://github.com/singularengine/aioros/blob/v$version/CHANGELOG.md"
printf '%s\n' "$notes" | awk -v limit="$limit" -v link="$link" '
  function flush() {
    if (kept && length(out) + length(block) + 400 <= limit) out = out block
    else { kept = 0; if (title != "") left = left (left == "" ? "" : ", ") title }
    block = ""
  }
  BEGIN { kept = 1 }
  /^### / { flush(); title = substr($0, 5) }
  { block = block $0 "\n" }
  END {
    flush()
    printf "%s\n### %s\n\nThese sections are too long for a GitHub release: they are in [CHANGELOG.md](%s).\n", out, left, link
  }
'
