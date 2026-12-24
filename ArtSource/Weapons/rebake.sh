#!/bin/zsh
# Usage: rebake.sh [size] file:Collection...   Models and bakes guns whose hands did not change, two at a time, makes the light copy for other players, and copies all into Unity.
cd "${0:A:h}/../.." || exit 1; S=4096; export QUICK=1; [[ $1 == <-> ]] && { S=$1; shift; }
B=/Applications/Blender.app/Contents/MacOS/Blender
one() { W=${1%%:*}; C=${1##*:}; O="$PWD/ArtSource/Weapons/export/$C"; U="$PWD/Brassfall/Assets/Brassfall/Art/Weapons/$C"; mkdir -p "$O"
  NO_PREVIEW=1 $B -b --factory-startup --python-exit-code 1 --python ArtSource/Weapons/$W.py -- "$PWD/ArtSource/Weapons/$W.blend" x.png "$PWD/ArtSource/HDRI/belfast_sunset.hdr" 200 > "$O/model.log" 2>&1 &&
  $B -b --factory-startup --python-exit-code 1 "ArtSource/Weapons/$W.blend" --python ArtSource/Weapons/bake_weapon.py -- $C "$O" $S > "$O/bake.log" 2>&1 &&
  $B -b --factory-startup --python-exit-code 1 --python ArtSource/Weapons/third_person.py -- "$O/$C.fbx" "$O/${C}_World.fbx" > "$O/world.log" 2>&1 &&
  cp -c "$O"/*.{png,fbx} "$U/" && echo "$C BAKED $(grep -ohE 'TRIS.*' "$O/bake.log")" || { echo "$C FAILED"; tail -4 "$O"/*.log; }; }
for g in $@; do one $g & (( ++n % 2 )) || wait; done; wait
