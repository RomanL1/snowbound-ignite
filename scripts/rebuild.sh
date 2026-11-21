#!/usr/bin/env bash
# Regenerate the greybox scene from GreyboxBuilder, then build the macOS player. Usage: scripts/rebuild.sh
# Use this after changing the course layout, materials or rider prefab in GreyboxBuilder.
set -euo pipefail
cd "$(dirname "$0")/.."
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.6.9f1/Unity.app/Contents/MacOS/Unity}"

"$UNITY" -batchmode -nographics -quit -projectPath . \
  -executeMethod Snowbound.EditorTools.BuildScript.SetupAndBuildScene -logFile scene.log || true

if grep -q "error CS" scene.log; then
  grep "error CS" scene.log | sort -u
  echo "Scene build failed: compile errors (see scene.log)" >&2
  exit 1
fi
if ! grep -q "Greybox scene built" scene.log; then
  echo "Scene build failed (see scene.log)" >&2
  exit 1
fi
echo "Scenes regenerated: FrontEnd + Greybox_Mountain, Greybox_Ridge, Greybox_Park"

exec scripts/build.sh
