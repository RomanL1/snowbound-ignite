#!/usr/bin/env bash
# Build the macOS player headless. Usage: scripts/build.sh
set -euo pipefail
cd "$(dirname "$0")/.."
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.6.9f1/Unity.app/Contents/MacOS/Unity}"

"$UNITY" -batchmode -nographics -quit -projectPath . \
  -executeMethod Snowbound.EditorTools.BuildScript.BuildMac -logFile build.log || true

if grep -q "error CS" build.log; then
  grep "error CS" build.log | sort -u
  echo "Build failed: compile errors (see build.log)" >&2
  exit 1
fi
if ! grep -q "Build Finished, Result: Success" build.log; then
  echo "Build failed (see build.log)" >&2
  exit 1
fi
echo "Build succeeded: Builds/macOS/SnowboundIgnite.app"
