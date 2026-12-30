#!/usr/bin/env bash
# Tells whether the secret parameters have a real value. Terraform creates them with a placeholder, which is their
# version 1: no value is read. Prints true or false.
set -euo pipefail

for name in DB/ConnectionString JWT/Key; do
  if ! version=$(aws ssm get-parameter --name "/booking-calendar/$name" --query Parameter.Version --output text 2>&1); then
    if [[ "$version" != *ParameterNotFound* ]]; then
      echo "$version" >&2
      exit 1
    fi
    version=0
  fi
  if [ "$version" -lt 2 ]; then
    echo false
    exit 0
  fi
done
echo true
