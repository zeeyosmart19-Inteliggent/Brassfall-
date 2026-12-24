#!/bin/zsh
# Writes down every program the graphics chip needs, so that the game can prepare them while a map loads. One file for each job in captures/pipelines,
# then "-bfSteps RangeScene.Pipelines" joins them into Resources/Pipelines. Usage: docs/trace.sh maps <map ...> | modes <mode ...>
cd "${0:A:h}/.." || exit 1
P="$PWD/captures/pipelines"; mkdir -p "$P"; W=$1; shift
for x in $@; do F="$P/$x.graphicsstate"; if [ $W = maps ]; then zsh docs/smoke.sh -bfMap $x -bfSync -bfSmokeTime 5 -bfTrace "$F" >/dev/null; L=docs/player.log; else TOUR_NAME=trace_$x zsh docs/tour.sh -bfTourMode $x -bfTrace "$F" >/dev/null; L=docs/trace_$x.log; fi; echo "$x $(grep -h 'TRACE ' $L)"; done
