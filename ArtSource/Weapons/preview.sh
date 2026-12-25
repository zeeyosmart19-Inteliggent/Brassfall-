#!/bin/zsh
# Usage: preview.sh <weaponFile>...   Models the guns and two pictures each, two guns at a time. No baking.
cd "${0:A:h}/../.." || exit 1; mkdir -p captures/models ArtSource/Weapons/export
one() { L=ArtSource/Weapons/export/$1.model.log; S_=$1.py; [ -f ArtSource/Weapons/$S_ ] || { grep -q "def ${1%%:*}()" ArtSource/Weapons/blades.py && S_=blades.py || S_=arsenal.py; }; GUN=$1 /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 --python ArtSource/Weapons/$S_ -- "$PWD/ArtSource/Weapons/$1.blend" "$PWD/captures/models/$1.png" "$PWD/ArtSource/HDRI/belfast_sunset.hdr" 200 > $L 2>&1 && echo "$1 $(grep TRIS $L)" || { echo "$1 FAILED"; grep -A12 Traceback $L | tail -9; }
  ffmpeg -v error -y -i captures/models/$1_side.png -i captures/models/$1_close.png -filter_complex hstack captures/models/$1_all.png; }
for w in $@; do one $w & (( ++n % ${JOBS_:-2} )) || wait; done; wait
