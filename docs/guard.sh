#!/bin/zsh
# Usage: docs/guard.sh <gigabytes> command...   Runs a command and stops this project's Unity if it uses more memory than that.
L=$1; shift; P="${0:A:h:h}/Brassfall"; "$@" & J=$!
while kill -0 $J 2>/dev/null; do for p in $(pgrep -f "MacOS/Unity -batchmode -projectPath $P"); do g=$(footprint -p $p 2>/dev/null | awk '/phys_footprint:/{v=$2; if($3=="MB")v/=1024; if($3=="KB")v/=1048576; print int(v); exit}'); [ "${g:-0}" -gt $L ] && { echo "GUARD: Unity used $g GB, stopping it"; kill $p; }; done; sleep 3; done; wait $J
