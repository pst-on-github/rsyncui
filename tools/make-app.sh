#!/bin/bash
# Builds "rsync UI.app" (self-contained, Apple Silicon) into dist/ and, with --install, copies it to /Applications.
#   tools/make-app.sh [--install]
set -euo pipefail
cd "$(dirname "$0")/.."

APP_NAME="rsync UI"
BUNDLE_ID="local.rsyncui"
RID=osx-arm64
VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' RsyncUi.csproj)
APP="dist/$APP_NAME.app"
PUBLISH=obj/publish-app

echo "Building $APP_NAME $VERSION ($RID)…"
rm -rf "$PUBLISH" "$APP"
dotnet publish RsyncUi.csproj -c Release -r "$RID" --self-contained true -o "$PUBLISH" -p:UseAppHost=true -v quiet -nologo

mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp -R "$PUBLISH"/. "$APP/Contents/MacOS/"
rm -f "$APP/Contents/MacOS/"*.pdb
cp Assets/AppIcon.icns "$APP/Contents/Resources/AppIcon.icns"

cat > "$APP/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key>               <string>$APP_NAME</string>
  <key>CFBundleDisplayName</key>        <string>$APP_NAME</string>
  <key>CFBundleIdentifier</key>         <string>$BUNDLE_ID</string>
  <key>CFBundleExecutable</key>         <string>RsyncUi</string>
  <key>CFBundleIconFile</key>           <string>AppIcon</string>
  <key>CFBundlePackageType</key>        <string>APPL</string>
  <key>CFBundleShortVersionString</key> <string>$VERSION</string>
  <key>CFBundleVersion</key>            <string>$VERSION</string>
  <key>LSMinimumSystemVersion</key>     <string>12.0</string>
  <key>NSHighResolutionCapable</key>    <true/>
  <key>NSPrincipalClass</key>           <string>NSApplication</string>
  <key>LSApplicationCategoryType</key>  <string>public.app-category.utilities</string>
</dict>
</plist>
PLIST

# Ad-hoc signature: required to run on Apple Silicon. Not notarized, so it is meant for this Mac.
codesign --force --deep --sign - "$APP"
codesign --verify --deep --strict "$APP"
echo "Built $APP ($(du -sh "$APP" | cut -f1))"

if [[ "${1:-}" == "--install" ]]; then
  pkill -x RsyncUi 2>/dev/null || true
  rm -rf "/Applications/$APP_NAME.app"
  cp -R "$APP" /Applications/
  echo "Installed to /Applications/$APP_NAME.app"
fi
