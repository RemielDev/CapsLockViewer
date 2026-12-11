#!/bin/zsh
# Signed Mac releases. Signing uses the Apple account in Xcode > Settings > Accounts (team TSCZ3RQMXU).
#   ./release.sh direct           notarized build/CapsLockViewer-<version>.dmg and .zip for GitHub
#   ./release.sh store            build/CapsLockViewer.pkg for the Mac App Store
#   ./release.sh store --upload   the same build, sent to App Store Connect
set -euo pipefail
cd "$(dirname "$0")"
TEAM="${TEAM:-TSCZ3RQMXU}"
export VERSION="${VERSION:-1.0.0}"
export BUILD="${BUILD:-1}"
MODE="${1:-}"
OPTION="${2:-}"
APP="build/Caps Lock Viewer.app"
BUNDLE=com.remielshirazi.capslockviewer

./build.sh

# Sign with no identity first, with the entitlements for this channel. The export re-signs and keeps them.
if [[ "$MODE" == store ]]; then
  codesign --force --options runtime --entitlements Resources/store.entitlements --sign - "$APP"
else
  codesign --force --options runtime --sign - "$APP"
fi

# Xcode exports an archive, so wrap the app in one.
rm -rf build/CLV.xcarchive build/export
mkdir -p build/CLV.xcarchive/Products/Applications
cp -R "$APP" build/CLV.xcarchive/Products/Applications/
info=build/CLV.xcarchive/Info.plist
plutil -create xml1 $info
plutil -insert ArchiveVersion -integer 2 $info
plutil -insert Name -string CapsLockViewer $info
plutil -insert SchemeName -string CapsLockViewer $info
plutil -insert CreationDate -date "$(date -u +%Y-%m-%dT%H:%M:%SZ)" $info
plutil -insert ApplicationProperties -dictionary $info
plutil -insert ApplicationProperties.ApplicationPath -string "Applications/Caps Lock Viewer.app" $info
plutil -insert ApplicationProperties.CFBundleIdentifier -string $BUNDLE $info
plutil -insert ApplicationProperties.CFBundleShortVersionString -string "$VERSION" $info
plutil -insert ApplicationProperties.CFBundleVersion -string "$BUILD" $info
plutil -insert ApplicationProperties.Team -string "$TEAM" $info

export_archive() {
  plutil -create xml1 build/export.plist
  plutil -insert method -string "$1" build/export.plist
  plutil -insert destination -string "$2" build/export.plist
  plutil -insert signingStyle -string automatic build/export.plist
  plutil -insert teamID -string "$TEAM" build/export.plist
  xcodebuild -exportArchive -archivePath build/CLV.xcarchive -exportPath build/export \
    -exportOptionsPlist build/export.plist -allowProvisioningUpdates
}

case "$MODE" in
  store)
    if [[ "$OPTION" == --upload ]]; then
      export_archive app-store-connect upload
      echo "Uploaded $VERSION ($BUILD). It appears in App Store Connect after processing."
    else
      export_archive app-store-connect export
      mv -f build/export/*.pkg build/CapsLockViewer.pkg
      pkgutil --check-signature build/CapsLockViewer.pkg
    fi
    ;;
  direct)
    export_archive developer-id upload
    echo "Waiting for Apple to notarize it"
    until xcodebuild -exportNotarizedApp -archivePath build/CLV.xcarchive -exportPath build/export; do
      sleep 30
    done
    spctl --assess --type execute --verbose "build/export/Caps Lock Viewer.app"
    rm -rf build/dmg
    mkdir -p build/dmg
    cp -R "build/export/Caps Lock Viewer.app" build/dmg/
    ln -s /Applications build/dmg/Applications
    hdiutil create -quiet -ov -volname "Caps Lock Viewer" -srcfolder build/dmg -format UDZO "build/CapsLockViewer-$VERSION-mac.dmg"
    rm -rf build/dmg
    ditto -c -k --keepParent "build/export/Caps Lock Viewer.app" "build/CapsLockViewer-$VERSION-mac.zip"
    echo "ready: build/CapsLockViewer-$VERSION-mac.dmg and .zip"
    ;;
  *) sed -n '2,5p' "$0" | sed 's/^# \{0,1\}//'; exit 2 ;;
esac
