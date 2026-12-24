#!/bin/zsh
# Usage: preview.sh <weaponFile>...   Models the guns and renders four pictures of each, two guns at a time. No baking.
cd "${0:A:h}/../.." || exit 1; mkdir -p captures/models ArtSource/Weapons/export
one() { L=ArtSource/Weapons/export/$1.model.log; /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 --python ArtSource/Weapons/$1.py -- "$PWD/ArtSource/Weapons/$1.blend" "$PWD/captures/models/$1.png" "$PWD/ArtSource/HDRI/belfast_sunset.hdr" 200 > $L 2>&1 && echo "$1 $(grep TRIS $L)" || { echo "$1 FAILED"; grep -A12 Traceback $L | tail -9; }
  ffmpeg -v error -y -i captures/models/$1_side.png -i captures/models/$1_fp.png -i captures/models/$1_close.png -i captures/models/$1_right.png -filter_complex "[0][1]hstack[a];[2][3]hstack[b];[a][b]vstack,scale=2000:-1" captures/models/$1_all.png; }
for w in $@; do one $w & (( ++n % 2 )) || wait; done; wait
