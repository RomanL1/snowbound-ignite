#!/usr/bin/env bash
# Run the built player.
#   scripts/run.sh                 windowed, for playtesting
#   scripts/run.sh --checks [list] headless phase checks (default "all"); exit 0 = pass
#   scripts/run.sh --smoke         headless 60 s autopilot smoke test
#   extra args after these are passed to the player
set -euo pipefail
cd "$(dirname "$0")/.."
PLAYER="Builds/macOS/SnowboundIgnite.app/Contents/MacOS/SNOWBOUND IGNITE"
[ -x "$PLAYER" ] || { echo "No build found. Run scripts/build.sh first." >&2; exit 1; }
LOG="$PWD/autotest.log"

case "${1:-}" in
  --checks)
    shift
    list="all"
    if [ $# -gt 0 ] && [[ "$1" != -* ]]; then list="$1"; shift; fi
    status=0
    "$PLAYER" -batchmode -nographics -autopilot -cheatboost -loopcourse -checks "$list" -autoquit 180 -logFile "$LOG" "$@" >/dev/null || status=$?
    grep -E '^\[AUTOTEST\] (CHECK|RESULT|SUMMARY)' "$LOG" || true
    exit $status
    ;;
  --smoke)
    shift
    status=0
    "$PLAYER" -batchmode -nographics -autopilot -autoquit 60 -logFile "$LOG" "$@" >/dev/null || status=$?
    grep -E '^\[AUTOTEST\] SUMMARY' "$LOG" || true
    exit $status
    ;;
  *)
    exec "$PLAYER" "$@"
    ;;
esac
