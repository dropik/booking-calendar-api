#!/usr/bin/env bash
# Joins the coverage of the test projects, and fails below 95% of the lines or 90% of the branches. Generated code is left out.
# Usage: .github/scripts/coverage.sh <folder with the test results> <folder for the report>
set -euo pipefail

dotnet reportgenerator \
  "-reports:$1/**/coverage.cobertura.xml" \
  "-targetdir:$2" \
  "-reporttypes:Html;TextSummary;MarkdownSummaryGithub" \
  '-filefilters:-*Migrations*;-*Connected Services*;-*/obj/*;-*\obj\*' \
  minimumCoverageThresholds:lineCoverage=95 \
  minimumCoverageThresholds:branchCoverage=90
