#!/bin/zsh
# Bots play without drawing on every map at once, one process per map. Usage: docs/map-trials.sh Mode [matches] [rounds] [seed] [maps A,B]
# Every map gets its own seeds. Never more than MAX (default 4) copies at once, none in the Dock.
cd "${0:A:h}/.." || exit 1
M=${1:-LastUnit}; N=${2:-2}; R=${3:-5}; S=${4:-1}; ALL=(${(s:,:)${5:-DrydockNine,KilnStreet,Line6Terminus,ColdLedger,TurbineHall,RedQuarry,MonsoonMarket,Sanatorium}}); K=0
for A in $ALL; do echo "$A|$A|$M|$N|$((S * 100 + K++))|$TRIAL_ARGS"; done | ROUNDS=$R SWEEP_OUT=docs/mt_$M zsh docs/sweep.sh
