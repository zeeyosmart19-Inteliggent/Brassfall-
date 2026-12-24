#!/bin/zsh
# Runs many bot trials, never more than MAX (default 4) at once and none in the Dock. Reads lines "label|map|mode|matches|seed|extra arguments".
# A run that takes over LIMIT seconds (default 400) is stopped. Ctrl-C or a stopped script stops its runs too.
cd "${0:A:h}/.." || exit 1
if [ "$1" = one ]; then
  IFS='|' read -r n m mode k s a <<< "$2"; O=${SWEEP_OUT:-docs/sweep}; mkdir -p "$O"; L="${O:A}/$n.log"; rm -f "$L"
  nice -n 10 "$TRIAL_APP" -batchmode -nographics -logFile "$L" -bfMap $m -bfTrial $k -bfSeed $s -bfMode $mode -bfRounds ${ROUNDS:-9} ${=a} >/dev/null 2>&1 & PID=$!
  trap 'kill -9 $PID 2>/dev/null' EXIT INT TERM HUP; for i in {1..${LIMIT:-400}}; do kill -0 $PID 2>/dev/null || break; sleep 1; done; kill -0 $PID 2>/dev/null && echo "$n TIMEOUT"
  echo "$n $(LC_ALL=C grep -ahoE 'west=[0-9]+ east=[0-9]+|attack=[0-9]+ defend=[0-9]+|ends=[^ ]+|stuck=[0-9]+|botMs=[0-9.]+' "$L" | paste -sd' ' -) ex=$(LC_ALL=C grep -ac Exception "$L")"; exit
fi
export TRIAL_APP="$(zsh docs/trial-app.sh)" || exit 1; [ -x "$TRIAL_APP" ] || exit 1
tr '\n' '\0' | xargs -0 -n 1 -P ${MAX:-4} zsh "$PWD/docs/sweep.sh" one
