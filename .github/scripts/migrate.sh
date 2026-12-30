#!/usr/bin/env bash
# Migrates the database of the environment whose deploy role is in use.
# The log is public: the connection string is masked in it, and the migrator never writes it.
set -euo pipefail

migrator="${1:?usage: migrate.sh <folder of the migrator>}"

connection=$(aws ssm get-parameter --name /booking-calendar/DB/ConnectionString --with-decryption --query Parameter.Value --output text)
# a percent sign starts an escape sequence in the commands of GitHub
mask() { echo "::add-mask::${1//%/%25}"; }
mask "$connection"
# errors can repeat a part of it only
while IFS= read -r -d ';' part || [ -n "$part" ]; do
  value="${part#*=}"
  value="${value# }"
  case "${part%%=*}" in
    *[Ss]erver* | *[Hh]ost* | *[Uu]id* | *[Uu]ser* | *[Pp]wd* | *[Pp]assword*)
      [ -z "$value" ] || mask "$value"
      ;;
  esac
done < <(printf '%s' "$connection")

DB__ConnectionString="$connection" dotnet "$migrator/BookingCalendarApi.Migrator.dll"
