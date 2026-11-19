#!/usr/bin/env bash
# Build, then run. Arguments go to scripts/run.sh, e.g.:
#   scripts/build-run.sh             build + play windowed
#   scripts/build-run.sh --checks    build + headless phase checks
set -euo pipefail
cd "$(dirname "$0")/.."
scripts/build.sh
exec scripts/run.sh "$@"
