#!/bin/bash
# Builds "Gloomy Cursor.app" in this folder, for Apple silicon and Intel. Needs only: xcode-select --install
set -e
cd "$(dirname "$0")"
APP="Gloomy Cursor.app"; TMP="$(mktemp -d)"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" "$TMP/i.iconset"
swiftc -O -target arm64-apple-macos14 Sources/*.swift -o "$TMP/arm" &
A=$!
swiftc -O -target x86_64-apple-macos14 Sources/*.swift -o "$TMP/intel" &
C=$!
(swiftc Sources/Rig.swift Sources/Clips.swift tools/icon.swift -o "$TMP/icon" && "$TMP/icon" "$TMP/i.iconset" && iconutil -c icns "$TMP/i.iconset" -o "$APP/Contents/Resources/AppIcon.icns") &
B=$!
wait $A; wait $B; wait $C
lipo -create "$TMP/arm" "$TMP/intel" -output "$APP/Contents/MacOS/GloomyCursor"
cat > "$APP/Contents/Info.plist" <<'P'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleName</key><string>Gloomy Cursor</string>
<key>CFBundleDisplayName</key><string>Gloomy Cursor</string>
<key>CFBundleIdentifier</key><string>local.osito.cursor</string>
<key>CFBundleExecutable</key><string>GloomyCursor</string>
<key>CFBundleIconFile</key><string>AppIcon</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>1.25</string>
<key>CFBundleVersion</key><string>1</string>
<key>LSMinimumSystemVersion</key><string>14.0</string>
<key>LSUIElement</key><true/>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
P
codesign --force --sign - "$APP"
echo "Ready: $APP"
