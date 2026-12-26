#!/bin/zsh
# Signs the Mac Xcode project and sends it to App Store Connect. Usage: Tools/appstore.sh <bundle id> <build number> <work folder>
# The Xcode project comes from Brassfall.Editor.BuildTool.MacXcode.
set -e
cd "$(dirname "$0")/.."
export DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer
ID=$1; NUMBER=$2; mkdir -p "$3"; WORK=${3:A}
PLIST=Builds/Xcode/Brassfall/Info.plist
set_key() { /usr/libexec/PlistBuddy -c "Set :$1 $2" $PLIST 2>/dev/null || /usr/libexec/PlistBuddy -c "Add :$1 string $2" $PLIST }
set_key CFBundleIdentifier "$ID"
set_key CFBundleShortVersionString 1.0
set_key CFBundleVersion "$NUMBER"
set_key NSLocalNetworkUsageDescription "'Brassfall uses the local network to find and host matches with players nearby.'"
# Unity reshapes the icon's corners on export, so the Mac icon file is made straight from the artwork.
SET="$WORK/AppIcon.iconset"; mkdir -p "$SET"
for size in 16 32 128 256 512; do
  sips -z $size $size Brassfall/Assets/Brassfall/Art/Icon/AppIcon.png --out "$SET/icon_${size}x${size}.png" >/dev/null
  sips -z $((size * 2)) $((size * 2)) Brassfall/Assets/Brassfall/Art/Icon/AppIcon.png --out "$SET/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$SET" -o Builds/Xcode/Brassfall/Resources/PlayerIcon.icns
xcodebuild -project Builds/Xcode/Xcode.xcodeproj -scheme Brassfall -configuration Release -archivePath "$WORK/Brassfall.xcarchive" \
  -derivedDataPath "$WORK/dd" PRODUCT_BUNDLE_IDENTIFIER="$ID" DEVELOPMENT_TEAM=DF2AJLD33D CODE_SIGN_STYLE=Automatic CODE_SIGN_IDENTITY="Apple Development" \
  CODE_SIGN_ENTITLEMENTS="$PWD/Tools/AppStore.entitlements" ENABLE_HARDENED_RUNTIME=YES -allowProvisioningUpdates archive > "$WORK/archive.txt" 2>&1
cat > "$WORK/export.plist" <<P
<?xml version="1.0" encoding="UTF-8"?>
<plist version="1.0"><dict>
  <key>method</key><string>app-store-connect</string>
  <key>destination</key><string>upload</string>
  <key>teamID</key><string>DF2AJLD33D</string>
  <key>signingStyle</key><string>automatic</string>
</dict></plist>
P
xcodebuild -exportArchive -archivePath "$WORK/Brassfall.xcarchive" -exportOptionsPlist "$WORK/export.plist" -exportPath "$WORK/export" -allowProvisioningUpdates > "$WORK/export.txt" 2>&1
