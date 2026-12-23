#!/bin/zsh
# Times the drawn game on each map, one after the other, and keeps a picture of each. Usage: docs/map-smoke.sh [maps A,B]
cd "${0:A:h}/.." || exit 1; mkdir -p captures/mapsmoke
for A in ${(s:,:)${1:-DrydockNine,KilnStreet,Line6Terminus,ColdLedger,TurbineHall,RedQuarry,MonsoonMarket,Sanatorium}}; do R=$(zsh docs/smoke.sh -bfMap $A); cp docs/player.log docs/smoke_$A.log; cp captures/smoke.png captures/mapsmoke/$A.png; echo "$A $(echo $R | grep -oE 'median=[^ ]+ p99=[^ ]+' | head -1) slowFrames=$(grep -c 'SMOKE slow' docs/smoke_$A.log) $(echo $R | grep -oE 'SMOKE_OK|SMOKE_FAILED|SMOKE_TIMEOUT' | tr '\n' ' ') exceptions=$(grep -c Exception docs/smoke_$A.log)"; done
