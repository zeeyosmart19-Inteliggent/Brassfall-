#!/bin/zsh
# Looks for washed-out views in the maps, one map at a time (LIGHT_JOBS=2 for two), silently. Usage: light.sh [maps A,B]   BF_BUILD = folder of the build. Pictures of the worst views: captures/light
cd "${0:A:h}/.." || exit 1; O="$PWD/captures/light"; mkdir -p "$O"; n=0
for M in ${(s:,:)${1:-DrydockNine,KilnStreet,Line6Terminus,ColdLedger,TurbineHall,RedQuarry,MonsoonMarket,Sanatorium}}; do
  find "$O" -name "${M}_*.jpg" -delete; (perl -e 'alarm 280; exec @ARGV' "$PWD/Builds/${BF_BUILD:-Mac}/Brassfall.app/Contents/MacOS/Brassfall" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$PWD/docs/light_$M.log" -bfMap $M -bfLight "$O" ${=LIGHT_ARGS} >/dev/null 2>&1) & (( ++n % ${LIGHT_JOBS:-1} )) || wait
done; wait; for M in ${(s:,:)${1:-DrydockNine,KilnStreet,Line6Terminus,ColdLedger,TurbineHall,RedQuarry,MonsoonMarket,Sanatorium}}; do grep -hE "^LIGHT_(MAP|FIGHT|LAMPVIEWS)" docs/light_$M.log || echo "$M FAILED"; done
