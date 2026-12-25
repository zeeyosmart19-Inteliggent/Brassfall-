#!/bin/zsh
# The built game plays itself (shoot, pump, reload) and saves pictures to captures/demo. Extra arguments go to the game, e.g. -bfFrom "x,y,z,yaw,pitch".
cd "${0:A:h}/.." || exit 1
OUT="$PWD/captures/demo"; L="$PWD/docs/demo.log"; mkdir -p "$OUT"; find "$OUT" -name "*.png" -delete
"$PWD/Builds/${BF_BUILD:-Mac}/Brassfall.app/Contents/MacOS/Brassfall" -screen-fullscreen 1 -screen-width 3024 -screen-height 1964 -logFile "$L" -bfDemo "$OUT" "$@" >/dev/null 2>&1 & PID=$!
for i in {1..60}; do kill -0 $PID 2>/dev/null || break; sleep 1; done
if kill -0 $PID 2>/dev/null; then echo "DEMO_TIMEOUT"; kill $PID; fi
wait $PID; echo "player exit $?"; grep -hE "DEMO_OK|Exception|Error|Crash" "$L" | grep -v memorysetup | grep -v "Configuration Param" | sort -u | head -8; ls "$OUT" | wc -l
