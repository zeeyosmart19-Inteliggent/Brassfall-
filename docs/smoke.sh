#!/bin/zsh
# Launches the built Mac game, lets it time itself, and fails if it crashed or took no picture.
cd "${0:A:h}/.." || exit 1
OUT="$PWD/captures/smoke.png"; L="$PWD/docs/player.log"; mkdir -p captures; rm -f "$OUT" "$L"
"$PWD/Builds/${SMOKE_BUILD:-Mac}/Brassfall.app/Contents/MacOS/Brassfall" -screen-fullscreen 1 -screen-width 3024 -screen-height 1964 -logFile "$L" -bfSmoke "$OUT" "$@" >/dev/null 2>&1 & PID=$!
for i in {1..60}; do kill -0 $PID 2>/dev/null || break; sleep 1; done
if kill -0 $PID 2>/dev/null; then echo "SMOKE_TIMEOUT"; kill $PID; fi
wait $PID; echo "player exit $?"; grep -hE "SMOKE |Exception|out of bounds|Crash" "$L" | grep -v memorysetup | grep -v "Configuration Param" | sort -u | head -8
[ -s "$OUT" ] && echo SMOKE_OK || { echo SMOKE_FAILED; exit 1; }
