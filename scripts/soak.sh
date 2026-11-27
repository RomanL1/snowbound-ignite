#!/usr/bin/env bash
# Long headless soak: every track, then Showoff and Freeride, with the perf probe. Fails on a non-zero player exit,
# an exception/error line, or a failing perf check. Usage: scripts/soak.sh [seconds-per-run]
set -uo pipefail
cd "$(dirname "$0")/.."
NEED_UNITY=0 source scripts/platform.sh
[ -x "$PLAYER" ] || { echo "No build found. Run scripts/build.sh first." >&2; exit 1; }
SECS="${1:-60}"
status=0
run() { # label args...
  local label="$1"; shift
  local log="$PWD/soak_${label}.log"
  echo "== soak $label"
  "$PLAYER" -batchmode -nographics -autopilot -cheatboost -loopcourse -checks perf,soak -autoquit "$SECS" -logFile "$log" "$@" >/dev/null 2>&1
  local rc=$?
  if [ $rc -ne 0 ]; then echo "  exit $rc"; status=1; fi
  if grep -Eq "Exception|NullReferenceException|error CS|Fatal|Aborting batchmode" "$log"; then
    echo "  exception/error in $log"; grep -E "Exception|NullReference|Fatal|Aborting" "$log" | head -3; status=1
  fi
  grep -E "^\[AUTOTEST\] (perf|RESULT)" "$log" | tail -2
}

for t in t1-1 t1-2 t1-3 t2-1 t2-2 t2-3 t3-1 t3-2 t3-3 t4-1 t4-2 t4-3; do
  run "$t" -track "$t"
done
run showoff -mode Showoff
run freeride -mode Freeride
echo "SOAK $([ $status -eq 0 ] && echo PASS || echo FAIL)"
exit $status
