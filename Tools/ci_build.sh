#!/bin/zsh
# CI entry point: Tools/ci_build.sh ios|ios-device|android|mac
# ios        -> Builds/iOS (Xcode project for the simulator SDK)
# ios-device -> Builds/iOS (Xcode project for devices; sign in Xcode / Codemagic)
# android    -> Builds/Android/StopConvoy.apk (needs Android Build Support)
# mac        -> Builds/Mac/StopConvoy.app (development, for soak tests)
set -e
cd "$(dirname "$0")/.."
UNITY=${UNITY:-/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/MacOS/Unity}
case "$1" in
  ios)        METHOD=BuildIOSSimulator; TARGET=iOS ;;
  ios-device) METHOD=BuildIOSDevice;    TARGET=iOS ;;
  android)    METHOD=BuildAndroidApk;   TARGET=Android ;;
  mac)        METHOD=BuildMacDev;       TARGET=OSXUniversal ;;
  *) echo "usage: $0 ios|ios-device|android|mac"; exit 2 ;;
esac
LOG="$PWD/../ci_$1.log"
"$UNITY" -batchmode -quit -nographics -projectPath "$PWD" -buildTarget $TARGET -executeMethod BuildScript.$METHOD -logFile "$LOG" \
  || { grep -E "error CS|Exception|Error building" "$LOG" | head -20; exit 1; }
grep "\[StopConvoy\]" "$LOG" | tail -1
