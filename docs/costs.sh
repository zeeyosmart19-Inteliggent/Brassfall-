#!/bin/zsh
# What each effect costs on one map, about 75 seconds. Usage: docs/costs.sh [map] [more options]
cd "${0:A:h}/.." || exit 1; M=${1:-DrydockNine}; L="$PWD/docs/costs_$M.log"; shift
"$PWD/Builds/${BF_BUILD:-Mac}/Brassfall.app/Contents/MacOS/Brassfall" -screen-fullscreen 1 -screen-width 3024 -screen-height 1964 -logFile "$L" -bfWatch -bfCosts -bfMap $M "$@" >/dev/null 2>&1 & P=$!
for i in {1..130}; do kill -0 $P 2>/dev/null || break; sleep 1; done; kill -0 $P 2>/dev/null && { echo TIMEOUT; kill $P; }
grep -hE '^COST|Exception' "$L"
