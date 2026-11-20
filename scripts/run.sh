#!/usr/bin/env bash
# Run the built player.
#   scripts/run.sh                 windowed, for playtesting
#   scripts/run.sh --checks [list] headless phase checks (default "all"); exit 0 = pass
#   scripts/run.sh --smoke         headless 60 s autopilot smoke test
#   scripts/run.sh --modes         headless Race ("all"), Showoff and Freeride checks; exit 0 = all pass
#   scripts/run.sh --lan           two headless copies race each other over LAN loopback; exit 0 = both pass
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
  --modes)
    shift
    status=0
    "$PLAYER" -batchmode -nographics -autopilot -cheatboost -loopcourse -checks all -autoquit 180 -logFile "$LOG" "$@" >/dev/null || status=1
    "$PLAYER" -batchmode -nographics -autopilot -cheatboost -mode Showoff -checks showoff,lap -autoquit 150 -logFile "$PWD/autotest_showoff.log" "$@" >/dev/null || status=1
    "$PLAYER" -batchmode -nographics -autopilot -mode Freeride -checks freeride,lap -autoquit 150 -logFile "$PWD/autotest_freeride.log" "$@" >/dev/null || status=1
    grep -hE '^\[AUTOTEST\] RESULT' "$LOG" "$PWD/autotest_showoff.log" "$PWD/autotest_freeride.log" || true
    exit $status
    ;;
  --lan)
    shift
    LOG2="$PWD/autotest2.log"
    a=0; b=0
    "$PLAYER" -batchmode -nographics -autopilot -mode Lan -checks lan -autoquit 150 -logFile "$LOG" "$@" >/dev/null & pid=$!
    sleep 2
    "$PLAYER" -batchmode -nographics -autopilot -mode Lan -checks lan -autoquit 150 -logFile "$LOG2" "$@" >/dev/null || b=$?
    wait $pid || a=$?
    grep -hE '^\[AUTOTEST\] (CHECK|RESULT)' "$LOG" "$LOG2" || true
    [ $a -eq 0 ] && [ $b -eq 0 ]
    exit $?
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
