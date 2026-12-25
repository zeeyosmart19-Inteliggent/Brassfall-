#!/bin/zsh
# The built game walks through menu, shop, a fight, death and the scoreboard and saves pictures to captures/tour.
cd "${0:A:h}/.." || exit 1
K=${TOUR_NAME:-tour}; OUT="$PWD/captures/$K"; L="$PWD/docs/$K.log"; mkdir -p "$OUT"; find "$OUT" -name "*.png" -delete
"$PWD/Builds/${BF_BUILD:-Mac}/Brassfall.app/Contents/MacOS/Brassfall" -screen-fullscreen 0 -screen-width ${TOUR_W:-2560} -screen-height ${TOUR_H:-1440} -logFile "$L" -bfTour "$OUT" "$@" >/dev/null 2>&1 & PID=$!
for i in {1..200}; do kill -0 $PID 2>/dev/null || break; sleep 1; done
if kill -0 $PID 2>/dev/null; then echo "TOUR_TIMEOUT"; kill $PID; fi
wait $PID; echo "player exit $?"; grep -hE "TOUR_OK|Exception|Error|Crash" "$L" | grep -v memorysetup | sort | uniq -c | sort -rn | head -8 | cut -c1-240; ls "$OUT" | wc -l
