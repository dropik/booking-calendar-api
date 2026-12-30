#!/usr/bin/env bash
# Runs terraform and writes only a summary to the log, which is public. The whole output goes to a file.
set -euo pipefail

file="${1:?usage: terraform-log.sh <file> <terraform arguments>}"
shift

if terraform "$@" -no-color >"$file" 2>&1; then
  grep -E '^  # .* (will|must) be |^Plan: |^No changes|^Apply complete' "$file" || true
else
  sed -n '/Error: /,$p' "$file"
  exit 1
fi
