#!/bin/zsh
# Unity -> Xcode -> iOS Simulator. Logs go to ../*.log
set -e
cd "$(dirname "$0")"
export DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer
UNITY=/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/MacOS/Unity
SIM=${SIM:-F9E8625F-0244-4E96-9CC1-5B0519282C2B}
"$UNITY" -batchmode -quit -nographics -projectPath "$PWD" -buildTarget iOS -executeMethod BuildScript.BuildIOSSimulator -logFile "$PWD/../build_ios.log"
xcodebuild -project Builds/iOS/Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Debug -sdk iphonesimulator \
  -destination 'generic/platform=iOS Simulator' -derivedDataPath Builds/DerivedData CODE_SIGNING_ALLOWED=NO build > ../xcodebuild.log 2>&1 \
  || { grep -E "error:" ../xcodebuild.log | head; exit 1; }
xcrun simctl install $SIM Builds/DerivedData/Build/Products/Debug-iphonesimulator/StopConvoy.app
xcrun simctl launch --terminate-running-process $SIM com.stopconvoy.game
