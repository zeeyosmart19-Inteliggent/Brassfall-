#!/bin/zsh
# Copies baked guns into Unity. Never while Unity works on this project. Usage: copy-guns.sh [Model...]; without names all of arsenal.txt.
cd "${0:A:h}/../.." || exit 1; for m in ${@:-$(cut -d: -f2 ArtSource/Weapons/arsenal.txt)}; do o=ArtSource/Weapons/export/$m; u=Brassfall/Assets/Brassfall/Art/Weapons/$m; [ -f $o/${m}_World.fbx ] || { echo "NOT BAKED $m"; continue; }; mkdir -p $u; for f in $o/*.{png,fbx}; do cmp -s $f $u/${f:t} || cp -c $f $u/; done; (( ++n )); done; echo "COPIED $n"
