#!/bin/zsh
# Bots play Holdout on four maps at once, about a minute. Usage: docs/holdout.sh [matches] [map ...]
cd "${0:A:h}/.." || exit 1; N=${1:-3}; shift; MAPS=($@); [ ${#MAPS} -eq 0 ] && MAPS=(DrydockNine KilnStreet TurbineHall Sanatorium); [ ${#MAPS} -gt 4 ] && { echo "4 maps at most"; exit 1; }
mkdir -p docs/holdout; G="$PWD/Builds/${BF_BUILD:-Mac}/Brassfall.app/Contents/MacOS/Brassfall"; P=()
for M in $MAPS; do nice -n 10 "$G" -batchmode -nographics -logFile "$PWD/docs/holdout/$M.log" -bfTrial $N -bfSeed 3 -bfMode Holdout -bfMap $M >/dev/null 2>&1 & P+=($!); done
for i in {1..240}; do L=0; for p in $P; do kill -0 $p 2>/dev/null && L=1; done; [ $L = 0 ] && break; sleep 1; done; for p in $P; do kill -0 $p 2>/dev/null && { echo "TIMEOUT $p"; kill $p; }; done
for M in $MAPS; do echo "$M waves:left $(grep -hoE 'Holdout [0-9]+:[0-9]+ [0-9.]+ min' docs/holdout/$M.log | cut -c9- | paste -sd, -) $(grep -hoE 'unfinished=[0-9]+|stuck=[0-9]+|botMs=[0-9.]+' docs/holdout/$M.log | paste -sd' ' -) exceptions=$(grep -c Exception docs/holdout/$M.log)"; done
