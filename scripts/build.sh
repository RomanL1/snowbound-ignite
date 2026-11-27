#!/usr/bin/env bash
# Build the player for the host OS (macOS or Linux) headless. Usage: scripts/build.sh
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/platform.sh

"$UNITY" -batchmode -nographics -quit -projectPath . \
  -executeMethod "$BUILD_METHOD" -logFile build.log || true

if grep -q "error CS" build.log; then
  grep "error CS" build.log | sort -u
  echo "Build failed: compile errors (see build.log)" >&2
  exit 1
fi
if ! grep -q "Build Finished, Result: Success" build.log; then
  echo "Build failed (see build.log)" >&2
  exit 1
fi
echo "Build succeeded: $BUILD_OUT"
