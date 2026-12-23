#!/bin/zsh
# Rebuilds the hero scene and photographs it.
cd "${0:A:h}/.." || exit 1
docs/run-method.sh Brassfall.Editor.WeaponImport.HeroScene hero || { echo LOOP_DONE; exit 1; }; grep -h "WEAPON_OK" docs/hero.log | head -2
docs/run-method.sh Brassfall.Editor.Capture.Run capture -captureOut "$PWD/captures/phase04" -captureSize 3840x2160 -captureScene Assets/Brassfall/Maps/HeroShot.unity
echo LOOP_DONE
