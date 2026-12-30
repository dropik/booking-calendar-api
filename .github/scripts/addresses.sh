#!/usr/bin/env bash
# Prints the address of the deployed API and the DNS records to add by hand, as Markdown.
# shellcheck disable=SC2016 # the backticks are Markdown
set -euo pipefail

show() { terraform -chdir=terraform output -json "$1" 2>/dev/null | jq -r "$2" 2>/dev/null || true; }
record='select(. != null) | "| \(.type) | `\(.name)` | `\(.value)` |"'

echo "API: $(show api_url .)"
records=$(show api_certificate_validation_record "$record"; show api_domain_record "$record")
if [ -n "$records" ]; then
  printf '\nDNS records:\n\n| Type | Name | Value |\n| --- | --- | --- |\n%s\n' "$records"
fi
