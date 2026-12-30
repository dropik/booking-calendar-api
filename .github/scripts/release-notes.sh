#!/usr/bin/env bash
# Prints the changes of a version from the changelog in README.md.
set -euo pipefail

version="${1:?usage: release-notes.sh <version>}"
notes=$(tr -d '\r' < README.md | awk -v title="### $version" '$0 == title { found = 1; next } found && /^#/ { exit } found' | sed '/^$/d')
if [ -z "$notes" ]; then
  echo "::error file=README.md::The changelog has no section \"### $version\"." >&2
  exit 1
fi
echo "$notes"
