#!/bin/zsh
# Bots play without drawing on every map at once, one process per map. Usage: docs/map-trials.sh Mode [matches] [rounds] [seed] [maps A,B]
# Prints one line per map: who wins, stuck bots and cost.
cd "${0:A:h}/.." || exit 1
M=${1:-LastUnit}; N=${2:-2}; R=${3:-5}; S=${4:-1}; ALL=(${(s:,:)${5:-DrydockNine,KilnStreet,Line6Terminus,ColdLedger,TurbineHall,RedQuarry,MonsoonMarket,Sanatorium}}); G="$PWD/Builds/Mac/Brassfall.app/Contents/MacOS/Brassfall"; PIDS=()
for A in $ALL; do F="$PWD/docs/mt_${M}_$A.log"; rm -f "$F"; "$G" -batchmode -nographics -logFile "$F" -bfMap $A -bfTrial $N -bfSeed $S -bfMode $M -bfRounds $R ${=TRIAL_ARGS} >/dev/null 2>&1 & PIDS+=($!); done
for i in {1..${TRIAL_MAX:-240}}; do L=0; for P in $PIDS; do kill -0 $P 2>/dev/null && L=1; done; [ $L = 0 ] && break; sleep 1; done
for P in $PIDS; do kill -0 $P 2>/dev/null && { echo "TRIAL_TIMEOUT $P"; kill $P; }; done
for A in $ALL; do F=docs/mt_${M}_$A.log; echo "$A: $(grep -h TRIAL_OK $F | sed 's/TRIAL_OK mode=[A-Za-z]* level=//' | cut -c1-330) stuckLines=$(grep -c 'TRIAL stuck' $F) exceptions=$(grep -c Exception $F)"; done
