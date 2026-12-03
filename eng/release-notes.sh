#!/usr/bin/env bash
set -euo pipefail
version="${1:?usage: eng/release-notes.sh <version>}"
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
printf '%s\n' "$notes" | sed -e '/./,$!d' -e ':a' -e '/^\n*$/{$d;N;ba' -e '}'
