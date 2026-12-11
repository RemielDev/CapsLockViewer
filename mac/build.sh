#!/bin/zsh
# Builds build/Caps Lock Viewer.app (universal, optimized). Signing and release live in release.sh.
set -euo pipefail
cd "$(dirname "$0")"
VERSION="${VERSION:-1.0.0}"
BUILD="${BUILD:-1}"
APP="build/Caps Lock Viewer.app"
rm -rf build/obj "$APP"
mkdir -p build/obj "$APP/Contents/MacOS" "$APP/Contents/Resources"
for arch in arm64 x86_64; do
  swiftc -O -wmo -swift-version 5 -target $arch-apple-macos13.0 \
    -framework AppKit -framework ServiceManagement -framework CoreText \
    Sources/*.swift -o build/obj/CapsLockViewer-$arch
done
lipo -create build/obj/CapsLockViewer-arm64 build/obj/CapsLockViewer-x86_64 -output "$APP/Contents/MacOS/CapsLockViewer"
strip -x "$APP/Contents/MacOS/CapsLockViewer"
sed -e "s/__VERSION__/$VERSION/" -e "s/__BUILD__/$BUILD/" Resources/Info.plist > "$APP/Contents/Info.plist"
"$APP/Contents/MacOS/CapsLockViewer" --export-icon build/obj/AppIcon.iconset
iconutil -c icns build/obj/AppIcon.iconset -o "$APP/Contents/Resources/AppIcon.icns"
printf 'APPL????' > "$APP/Contents/PkgInfo"
codesign --force --options runtime --sign - "$APP"
echo "built $APP ($(du -sh "$APP" | cut -f1))"
