#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
out="$PWD/build"
mkdir -p "$out"

xcrun clang++ -std=c++17 -Wall -Wextra -O2 Tests.cpp -o "$out/Tests"
"$out/Tests"
flags=(-std=c++17 -Wall -O2 -fobjc-arc -framework Cocoa -framework ScreenSaver -framework CoreGraphics -framework CoreText)
xcrun clang++ "${flags[@]}" Smoke.mm -o "$out/Smoke"

build_saver() {
    local name="$1" principal="$2" guide="$3"
    local bundle="$out/$name.saver" exe="${name// /}"
    local plist="$bundle/Contents/Info.plist"
    mkdir -p "$bundle/Contents/MacOS" "$bundle/Contents/Resources"
    cat > "$plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
    <key>CFBundleDevelopmentRegion</key><string>en</string>
    <key>CFBundleExecutable</key><string>$exe</string>
    <key>CFBundleIdentifier</key><string>io.github.miroslawstaron.$exe</string>
    <key>CFBundleName</key><string>$name</string>
    <key>CFBundlePackageType</key><string>BNDL</string>
    <key>CFBundleShortVersionString</key><string>1.3</string>
    <key>CFBundleVersion</key><string>130</string>
    <key>LSMinimumSystemVersion</key><string>12.0</string>
    <key>NSPrincipalClass</key><string>$principal</string>
</dict></plist>
PLIST
    plutil -lint "$plist"
    if [[ "$guide" == 1 ]]; then
        cp ../shared/Guide.txt "$bundle/Contents/Resources/Guide.txt"
    fi
    xcrun clang++ "${flags[@]}" -bundle -arch arm64 -arch x86_64 -mmacosx-version-min=12.0 \
        -DVERDANT_GUIDE="$guide" VerdantView.mm -o "$bundle/Contents/MacOS/$exe"
    lipo "$bundle/Contents/MacOS/$exe" -verify_arch arm64 x86_64
    codesign --force --sign - "$bundle"
    codesign --verify --strict "$bundle"
    "$out/Smoke" "$bundle" "$guide"
    ditto -c -k --keepParent "$bundle" "$out/$exe-macOS.zip"
}
build_saver "Verdant" VerdantView 0
build_saver "Verdant Guide" VerdantGuideView 1
