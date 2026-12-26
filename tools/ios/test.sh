#!/bin/bash
# Runs the tests on an iPhone simulator, with the keyboard turned on there. Usage: test.sh <results folder>
set -euo pipefail
results=$(mkdir -p "$1" && cd "$1" && pwd)
cd "$(dirname "$0")/../../src/GreekReFlow.iOS"

device=$(xcrun simctl list devices available -j | python3 -c '
import json, sys
runtimes = json.load(sys.stdin)["devices"]
newest = max((r for r in runtimes if "iOS" in r and any("iPhone" in d["name"] for d in runtimes[r])), key=lambda r: [int(n) for n in r.split("iOS-")[1].split("-")])
print(next(d["udid"] for d in runtimes[newest] if "iPhone" in d["name"]))
print(newest, file=sys.stderr)')
xcrun simctl boot "$device" || true
xcrun simctl bootstatus "$device" -b > /dev/null

xcodebuild build-for-testing -project GreekReFlow.xcodeproj -scheme GreekReFlow -destination "id=$device" \
    -derivedDataPath "$results/derived" -quiet CODE_SIGN_IDENTITY=-
xcrun simctl install "$device" "$results"/derived/Build/Products/*-iphonesimulator/GreekReFlow.app

# The keyboards of the simulator, ours first, as Settings would write them.
id=io.github.jemangr.greekreflow.keyboard
xcrun simctl spawn "$device" defaults write -g AppleKeyboards -array "$id" "en_US@sw=QWERTY;hw=Automatic"
xcrun simctl spawn "$device" defaults write -g AppleKeyboardsExpanded -int 1
xcrun simctl spawn "$device" defaults write com.apple.keyboard.preferences DidShowContinuousPathIntroduction -bool true
xcrun simctl spawn "$device" defaults write com.apple.Preferences KeyboardLastUsed "$id"
xcrun simctl spawn "$device" defaults write com.apple.iphonesimulator ConnectHardwareKeyboard -bool false
defaults write com.apple.iphonesimulator ConnectHardwareKeyboard -bool false
xcrun simctl shutdown "$device"
xcrun simctl boot "$device"
xcrun simctl bootstatus "$device" -b > /dev/null

TEST_RUNNER_SHOTS="$results" xcodebuild test-without-building -project GreekReFlow.xcodeproj -scheme GreekReFlow \
    -destination "id=$device" -derivedDataPath "$results/derived" -resultBundlePath "$results/tests.xcresult"
