#!/bin/zsh
# Usage: build_weapon.sh <weaponFile> <Collection> [size]   Models the gun, then bakes gun and both arms at once, then copies them into Unity.
cd "${0:A:h}/.." || exit 1; W=$1; C=$2; S=${3:-4096}; B=/Applications/Blender.app/Contents/MacOS/Blender; O="$PWD/ArtSource/Weapons/export/$C"; U="$PWD/Brassfall/Assets/Brassfall/Art/Weapons/$C"; mkdir -p "$O" "$U" captures/models
$B -b --factory-startup --python-exit-code 1 --python ArtSource/Weapons/$W.py -- "$PWD/ArtSource/Weapons/$W.blend" "$PWD/captures/models/$W.png" "$PWD/ArtSource/HDRI/belfast_sunset.hdr" 200 > "$O/model.log" 2>&1 || { tail -8 "$O/model.log"; echo WEAPON_FAILED; exit 1; }
$B -b --factory-startup --python-exit-code 1 "ArtSource/Weapons/$W.blend" --python ArtSource/Weapons/bake_weapon.py -- $C "$O" $S > "$O/bake.log" 2>&1 & G=$!
ArtSource/Characters/build_arms.sh $W $C $S > "$O/arms.log" 2>&1; wait $G || { tail -8 "$O/bake.log"; echo WEAPON_FAILED; exit 1; }
[ $(grep -c ARMS_OK "$O/arms.log") = 2 ] || { tail -8 "$O/arms.log"; echo ARMS_FAILED; exit 1; }
cp -c "$O"/*.{png,fbx} "$U/"; cp -c ArtSource/Characters/export/$C/*.{png,fbx} "$U/"; grep -hE "PARTS|TRIS" "$O"/*.log; echo WEAPON_BUILT
