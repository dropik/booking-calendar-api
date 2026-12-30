#!/usr/bin/env bash
# Checks that the deployed version answers, reaches its database and asks for a login.
# It never calls anything that reaches the police, ISTAT or Iperbooking.
set -euo pipefail

url="${1:?usage: smoke-test.sh <url> <commit>}"
commit="${2:?usage: smoke-test.sh <url> <commit>}"
attempts="${ATTEMPTS:-12}"

get() { curl --silent --max-time 35 --write-out '\n%{http_code}' "$url$1" || true; }

expected=$(printf '{"commit":"%s","database":"ok"}\n200' "$commit")
for ((attempt = 1; attempt <= attempts; attempt++)); do
  answer=$(get /health)
  [ "$answer" = "$expected" ] && break
  echo "Attempt $attempt: $(tr '\n' ' ' <<<"$answer")"
  if [ "$attempt" = "$attempts" ]; then
    echo "::error::The deployed API is not healthy."
    exit 1
  fi
  sleep 5
done
echo "Healthy."

status=$(get /api/v1/floors | tail -n 1)
if [ "$status" != 401 ]; then
  echo "::error::A request without a login got $status instead of 401."
  exit 1
fi
echo "Requests without a login are refused."
