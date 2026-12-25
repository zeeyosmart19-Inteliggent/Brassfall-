#!/bin/zsh
# What one game copy keeps in memory while it goes through its guns. Usage: memory.sh <seconds> [game arguments]. Prints MB (footprint, and the part used for graphics).
cd "${0:A:h}/.." || exit 1; T=$1; shift; "$PWD/Builds/${BF_BUILD:-Mac}/Brassfall.app/Contents/MacOS/Brassfall" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$PWD/docs/memory.log" "$@" >/dev/null 2>&1 & P=$!
for i in {1..$((T / 8))}; do sleep 8; kill -0 $P 2>/dev/null || break; footprint $P 2>/dev/null | awk -v t=$((i*8)) '/phys_footprint:/ {a=$2$3} /IOAccelerator|IOSurface|graphics/ {g=g" "$1$2" "$NF} /Footprint:/ {f=$0} END {print t"s", f, g}' | cut -c1-260; done
kill $P 2>/dev/null; wait $P 2>/dev/null; true
