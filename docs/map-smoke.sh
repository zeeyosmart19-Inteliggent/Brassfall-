#!/bin/zsh
# Times the drawn game on each map, one after the other, and keeps a picture of each. Usage: docs/map-smoke.sh [maps A,B]   SMOKE_TIME = seconds per map
cd "${0:A:h}/.." || exit 1; mkdir -p captures/mapsmoke
for A in ${(s:,:)${1:-DrydockNine,KilnStreet,Line6Terminus,ColdLedger,TurbineHall,RedQuarry,MonsoonMarket,Sanatorium}}; do
  Q=$(zsh docs/quiet.sh ${QUIET_WAIT:-60}) || Q="$Q(BUSY)"; W=$(mktemp); (while sleep 4; do QUIET=0 zsh docs/quiet.sh 0; done > $W) & J=$!
  R=$(zsh docs/smoke.sh -bfMap $A -bfSmokeTime ${SMOKE_TIME:-8}); kill $J 2>/dev/null; L=docs/smoke_$A.log; cp docs/player.log $L; cp captures/smoke.png captures/mapsmoke/$A.png
  echo "$A $(grep -hoE 'median=[^ ]+ p99=[^ ]+' $L | head -1) slow=$(grep -c 'SMOKE slow' $L) worst=$(grep -h 'SMOKE slow' $L | awk '{print $4+0}' | sort -n | tail -1)ms $(echo $R | grep -oE 'SMOKE_OK|SMOKE_FAILED|SMOKE_TIMEOUT' | tr '\n' ' ')exceptions=$(grep -c Exception $L) others: before $Q% during $(tr '\n' ',' < $W)"
done
