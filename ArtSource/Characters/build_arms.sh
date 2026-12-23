#!/bin/zsh
# Usage: build_arms.sh <weaponFile> <Collection> [textureSize]   Builds both arms at the same time, one job each.
cd "${0:A:h}/../.." || exit 1; W=$1; C=$2; S=${3:-4096}; O="$PWD/ArtSource/Characters/export/$C"; mkdir -p "$O"
for side in L R; do
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup "ArtSource/Weapons/$W.blend" --python ArtSource/Characters/fp_arms.py -- $C "ArtSource/Characters/${W}_pose.json" "$O/${C}_Arm$side.blend" $side "$O" $S > "$O/build_$side.log" 2>&1 &
done; wait
grep -hE "ARMS_OK|SLEEVE|DRESS|SKIN|BAKED|Error|error|Traceback" "$O"/build_?.log; ls "$O" | grep -c -E "png|fbx"
