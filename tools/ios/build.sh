#!/bin/bash
# Builds what the Xcode project needs, on a Mac with Xcode, .NET 10 and XcodeGen (brew install xcodegen):
# the engine as a framework for iPhone and simulator, its word list, and the project itself.
# Then: open src/GreekReFlow.iOS/GreekReFlow.xcodeproj
set -euo pipefail
cd "$(dirname "$0")/../.."
app=src/GreekReFlow.iOS
build=$app/build
rm -rf "$build"
mkdir -p "$build"

dotnet run -c Release --project tools/ios/words -- "$build"

# The simulator runs on the Mac's own processor.
simulator=iossimulator-$([ "$(uname -m)" = arm64 ] && echo arm64 || echo x64)
frameworks=()
for rid in ios-arm64 $simulator; do
    dotnet publish $app/Engine -c Release -r $rid -o "$build/$rid"
    framework=$build/$rid/GreekReFlowEngine.framework
    mkdir "$framework"
    cp "$build/$rid/GreekReFlowEngine.dylib" "$framework/GreekReFlowEngine"
    install_name_tool -id @rpath/GreekReFlowEngine.framework/GreekReFlowEngine "$framework/GreekReFlowEngine"
    strip -x "$framework/GreekReFlowEngine"
    platform=$([ $rid = ios-arm64 ] && echo iPhoneOS || echo iPhoneSimulator)
    minimum=$(vtool -show-build "$framework/GreekReFlowEngine" | awk '/minos/ { print $2 }')
    plist=$framework/Info.plist
    for entry in "CFBundleName string GreekReFlowEngine" "CFBundleExecutable string GreekReFlowEngine" \
        "CFBundleIdentifier string io.github.jemangr.greekreflow.engine" "CFBundlePackageType string FMWK" \
        "CFBundleShortVersionString string 1.3.3" "CFBundleVersion string 1" "MinimumOSVersion string $minimum" \
        "CFBundleSupportedPlatforms array" "CFBundleSupportedPlatforms:0 string $platform"; do
        /usr/libexec/PlistBuddy -c "Add :$entry" "$plist" > /dev/null
    done
    codesign --force --sign - "$framework"
    frameworks+=(-framework "$framework")
done
xcodebuild -create-xcframework "${frameworks[@]}" -output "$build/GreekReFlowEngine.xcframework"
rm -rf "$build/ios-arm64" "$build/$simulator"

(cd $app && xcodegen generate)
