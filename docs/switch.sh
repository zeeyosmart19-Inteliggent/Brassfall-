#!/bin/zsh
# Plays every map one after another in one sitting, the way a person does, and checks that each is really drawn. Pictures: captures/switch.
cd "${0:A:h}/.." || exit 1
N=${SWITCH_NAME:-switch}; OUT="$PWD/captures/$N"; L="$PWD/docs/$N.log"; mkdir -p "$OUT"; find "$OUT" -name "*.jpg" -delete
caffeinate -dimsu -t 420 &
"$PWD/Builds/${BF_BUILD:-Mac}/Brassfall.app/Contents/MacOS/Brassfall" -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile "$L" -bfSwitch "$OUT" "$@" >/dev/null 2>&1 & PID=$!
for i in {1..400}; do kill -0 $PID 2>/dev/null || break; sleep 1; done
if kill -0 $PID 2>/dev/null; then echo "SWITCH_TIMEOUT"; kill $PID; fi
wait $PID; echo "player exit $?"; grep -hE "^SWITCH" "$L"; grep -hE "Exception|Error" "$L" | grep -v memorysetup | sort | uniq -c | head -8 | cut -c1-240; grep -q SWITCH_OK "$L"
