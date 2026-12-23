#!/bin/zsh
# Usage: docs/light-all.sh outFolder [KilnStreet,...]   Rebuilds maps, checks them, bakes them with two Unitys at once (second one in a copy of the project) and photographs them.
# Needs TWIN=folder with a clone of Brassfall and docs in it.
cd "${0:A:h}/.." || exit 1; OUT=$1; ALL=(${(s:,:)${2:-MonsoonMarket,KilnStreet,ColdLedger,Sanatorium,TurbineHall,Line6Terminus,RedQuarry}}); export CAP=$PWD/captures; D=Brassfall/Assets/Brassfall/Maps
zsh docs/maps.sh ${(j:,:)ALL} | grep -vE "MAPBUILD_OK|NAV_OK|^MAP " ; grep -q "compiler errors" docs/maps.log && exit 1
A=(); B=(); i=0; for m in $ALL; do (( i++ % 2 )) && B+=$m || A+=$m; done
zsh docs/guard.sh 13 zsh docs/bake.sh ${(j:,:)A} $OUT > docs/light_a.log 2>&1 & JA=$!
if [ ${#B} -gt 0 ]; then
  rsync -a --delete Brassfall/Assets/ "$TWIN/Brassfall/Assets/"; rsync -a --exclude '*.log' docs/ "$TWIN/docs/"
  zsh "$TWIN/docs/guard.sh" 13 zsh "$TWIN/docs/bake.sh" ${(j:,:)B} $OUT > docs/light_b.log 2>&1; RB=$?
fi; wait $JA; RA=$?
for m in $B; do cp "$TWIN/$D/$m.unity" "$TWIN/$D/${m}_LightingData.asset"* "$TWIN/$D/${m}_Probes"* $D/; cp "$TWIN/docs/bake_$m.log" docs/; done
cat docs/light_a.log docs/light_b.log 2>/dev/null | grep -E "LIGHT_OK|LIGHT_BAD|TIMEOUT|error|GUARD|Exception"; echo "main $RA twin ${RB:-0}"
for m in $ALL; do zsh docs/sheet.sh captures/$OUT $m & done; wait
