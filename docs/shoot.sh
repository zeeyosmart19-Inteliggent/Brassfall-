#!/bin/zsh
# Usage: docs/shoot.sh outFolder [KilnStreet,RedQuarry]   Rebuilds maps, checks their layout and photographs them, one sheet per map.
cd "${0:A:h}/.." || exit 1
N=${2:-KilnStreet,Line6Terminus,ColdLedger,TurbineHall,RedQuarry,MonsoonMarket,Sanatorium}; S=(); for m in ${(s:,:)N}; do S+=(Assets/Brassfall/Maps/$m.unity); done
zsh docs/run-method.sh Brassfall.Editor.Batch.Run maps -bfSteps ${STEPS:-MapScenes.Build,MapCheck.Run,Capture.Run} -bfMaps $N -captureScene ${(j:,:)S} -captureSize ${SIZE:-1920x1080} -captureOut "$PWD/captures/$1" | grep -vE "MAPBUILD_OK"
grep -hE '^CHECK|MAPBUILD_BAD' docs/maps.log | cut -c1-180; for m in ${(s:,:)N}; do zsh docs/sheet.sh captures/$1 $m & done; wait
