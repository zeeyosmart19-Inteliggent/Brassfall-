#!/bin/zsh
# Usage: crust.sh [size] [job:Part ...]   Bakes the crusted body and hands and copies them into Unity. Jobs: body arm_L arm_R, each with an optional part (body:Gear).
# One after the other: three at once run out of graphics memory at 4096, and Blender then writes empty pictures without an error.
cd "${0:A:h}/../.." || exit 1; S=${1:-4096}; E="$PWD/ArtSource/Characters/export/Crusted"; A="$PWD/Brassfall/Assets/Brassfall/Art"; B=/Applications/Blender.app/Contents/MacOS/Blender; export QUICK=1; mkdir -p "$E/arm" "$A/Weapons/CrustHands"
J=(${@:2}); [[ ${#J} -eq 0 ]] && J=(body arm_L arm_R)
for j in $J; do
  n=${j%%:*}; unset ONLY; [[ $j == *:* ]] && export ONLY=${j##*:}
  if [[ $n == body ]]; then a=(body ferrymen "$A/Characters/Fighters" "$E"); else a=(arm ${n#arm_} "$A/Weapons/TallisT4/TallisT4" "$E/arm"); fi
  $B -b --factory-startup --python-exit-code 1 --python ArtSource/Characters/crust.py -- $a $S > "$E/$n.log" 2>&1
  if ! grep -q CRUST_OK "$E/$n.log" || grep -q 'Insufficient Memory' "$E/$n.log"; then echo "FAILED $j, see $E/$n.log"; exit 1; fi; echo "OK $j"
done
mkdir -p "$A/Characters/Crusted"; cp -c "$E"/crusted_*.png "$E"/crystal_*.png "$E"/crystals.fbx "$A/Characters/Crusted/"; cp -c "$E"/arm/CrustHands_*.png "$E"/arm/crystals_?.fbx "$A/Weapons/CrustHands/"
for s in L R; do cp -c "$A/Weapons/TallisT4/TallisT4_Arm$s.fbx" "$A/Weapons/CrustHands/CrustHands_Arm$s.fbx"; done; echo COPIED
