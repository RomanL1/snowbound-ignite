#!/usr/bin/env bash
# Build the player for the host OS (macOS or Linux) headless. Usage: scripts/build.sh
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/platform.sh

LOG="$PWD/build.log"
rm -f "$LOG"
# Unity builds incrementally and may leave the launcher untouched, so freshness is judged on the
# whole output folder (the data files are always rewritten), against a stamp taken before the build.
case "$BUILD_OUT" in
  *.app) OUT_DIR="$BUILD_OUT" ;;
  *) OUT_DIR="$(dirname "$BUILD_OUT")" ;;
esac
STAMP="$(mktemp)"
trap 'rm -f "$STAMP"' EXIT
sleep 1  # mtimes may have 1 s resolution

status=0
"$UNITY" -batchmode -nographics -quit -projectPath . \
  -executeMethod "$BUILD_METHOD" -logFile "$LOG" || status=$?

if [ ! -f "$LOG" ]; then
  echo "Build failed: Unity wrote no log (exit $status)" >&2
  exit 1
fi
if grep -q "No valid Unity Editor license found" "$LOG"; then
  echo "Build failed: Unity Editor has no valid license (see build.log)" >&2
  exit 1
fi
if [ "$status" -ne 0 ]; then
  if [ "$status" -eq 198 ] || [ "$status" -eq 199 ]; then
    echo "Build failed: Unity Editor has no valid license (exit $status, see build.log)" >&2
  else
    echo "Build failed: Unity exited $status (see build.log)" >&2
  fi
  tail -n 20 "$LOG" >&2
  exit 1
fi
if grep -q "error CS" "$LOG"; then
  grep "error CS" "$LOG" | sort -u
  echo "Build failed: compile errors (see build.log)" >&2
  exit 1
fi
if ! grep -q "Build Finished, Result: Success" "$LOG"; then
  echo "Build failed (see build.log)" >&2
  exit 1
fi

# A success line alone is not enough: a stale log must never pass for a fresh build.
if [ ! -e "$PLAYER" ] || [ -z "$(find "$OUT_DIR" -type f -newer "$STAMP" 2>/dev/null | head -n 1)" ]; then
  echo "Build failed: player was not refreshed (see build.log)" >&2
  exit 1
fi
echo "Build succeeded: $BUILD_OUT"
