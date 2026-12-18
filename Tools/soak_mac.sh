#!/bin/zsh
# Headless soak test: build a macOS dev player and let the autoplay bot play for N seconds.
# Prints state transitions (with the run time), [Perf] GC lines and exceptions.
# Usage: Tools/soak_mac.sh [seconds] [--no-build]     EXTRA=-bot-idle checks the lose path.
set -e
cd "$(dirname "$0")/.."
SECS=${1:-120}
EXTRA=${EXTRA:-}
UNITY=/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/MacOS/Unity
mkdir -p Logs
LOG="$PWD/Logs/soak_mac.log"
if [[ "$2" != "--no-build" ]]; then
  "$UNITY" -batchmode -quit -nographics -projectPath "$PWD" -executeMethod BuildScript.BuildMacDev -logFile "$PWD/Logs/build_mac.log" 2>/dev/null \
    || { grep -E "error CS|Exception" Logs/build_mac.log | sort -u | head -30; exit 1; }
fi
rm -f $LOG
"Builds/Mac/StopConvoy.app/Contents/MacOS/Stop the Convoy" -batchmode -autoplay ${=EXTRA} -logFile $LOG &
PID=$!
perl -e "select(undef,undef,undef,$SECS)"
kill $PID 2>/dev/null || true
grep -E "^\[StopConvoy\]|^\[Perf\]|Exception" $LOG || true
grep -A4 "Exception" $LOG | grep "  at " | head -8 || true
