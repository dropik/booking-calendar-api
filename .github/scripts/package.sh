#!/usr/bin/env bash
# Builds what is deployed: the Lambda package and the tool that migrates the database.
set -euo pipefail

out="${1:?usage: package.sh <output folder>}"
mkdir -p "$out"
out=$(cd "$out" && pwd)
work=$(mktemp -d)

# without a runtime identifier: the same files run on the arm64 Lambda and on the x64 runner
dotnet publish BookingCalendarApi --configuration Release --output "$work/api"
dotnet publish BookingCalendarApi.Migrator --configuration Release --output "$work/migrator"

(cd "$work/api" && zip --quiet --recurse-paths "$out/lambda.zip" .)
tar --create --gzip --file "$out/migrator.tar.gz" --directory "$work/migrator" .
