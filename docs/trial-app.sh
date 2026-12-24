#!/bin/zsh
# Prints the program for bot trials: a copy of the newest build that never shows in the Dock. The copy shares its data on disk, so it takes no extra room.
cd "${0:A:h}/.." || exit 1
A=Builds/Mac/Brassfall.app; T=Builds/Trial/Brassfall.app; KEY=$(stat -f %m "$A/Contents/Info.plist" "$A/Contents/Resources/Data/Managed" 2>/dev/null | paste -sd- -)
if [ "$(cat Builds/Trial/key 2>/dev/null)" != "$KEY" ]; then
  mkdir -p Builds/Trial; N="$PWD/Builds/Trial/Brassfall.app"; [ -d "$N" ] && rm -r "$N"
  cp -cR "$A" "$T" && plutil -replace LSBackgroundOnly -bool YES "$T/Contents/Info.plist" && plutil -replace CFBundleIdentifier -string game.brassfall.trial "$T/Contents/Info.plist" && codesign --force --sign - "$T" 2>/dev/null && echo "$KEY" > Builds/Trial/key || { echo "trial copy failed" >&2; exit 1; }
fi
echo "$PWD/$T/Contents/MacOS/Brassfall"
