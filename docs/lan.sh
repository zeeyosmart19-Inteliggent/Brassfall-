#!/bin/zsh
# Real builds play a match against each other on this Mac, with nobody at the keyboard.
# Usage: docs/lan.sh [guests] [delay ms] [loss %] [mode] [per team] [cheat factor for the first guest]
# LAN_ROUND = seconds a round lasts.
# LAN_MAP = map the host opens; guests start on their own map and have to follow.
# LAN_WIN = kills or rounds needed (short by default), LAN_TAG = name for the logs so several tests can run at once, LAN_MAX = seconds allowed.
cd "${0:A:h}/.." || exit 1
N=${1:-1}; D=${2:-0}; L=${3:-0}; M=${4:-Crossfire}; T=${5:-4}; X=${6:-}; K=${LAN_TAG:-a}; G="$PWD/Builds/${BF_BUILD:-Mac}/Brassfall.app/Contents/MacOS/Brassfall"; P=$((47800 + RANDOM % 900)); PIDS=(); find docs -name "lan_${K}_*.log" -delete
"$G" -batchmode -nographics -logFile "$PWD/docs/lan_${K}_host.log" ${=LAN_MAP:+-bfMap $LAN_MAP} -bfHost $T -bfPort $P -bfMode $M -bfWin ${LAN_WIN:-12} ${=LAN_ROUND:+-bfRoundTime $LAN_ROUND} -bfProbe -bfNetDelay $((D / 2)) -bfNetLoss $L >/dev/null 2>&1 & PIDS+=($!)
sleep 4
for i in {1..$N}; do E=(); [ $i = 1 ] && [ -n "$X" ] && E=(-bfCheat $X); "$G" -batchmode -nographics -logFile "$PWD/docs/lan_${K}_guest$i.log" -bfJoin 127.0.0.1:$P -bfToken $(printf '%016x%016x' $((i * 7919 + 11)) $((i * 104729 + 5))) -bfProbe -bfNetDelay $((D / 2)) -bfNetLoss $L $E >/dev/null 2>&1 & PIDS+=($!); done
for i in {1..${LAN_MAX:-90}}; do A=0; for Q in $PIDS; do kill -0 $Q 2>/dev/null && A=1; done; [ $A = 0 ] && break; sleep 1; done
for Q in $PIDS; do kill -0 $Q 2>/dev/null && { echo "LAN_TIMEOUT $K $Q"; kill $Q; }; done
for F in docs/lan_${K}_*.log; do echo "$(basename $F .log): $({ grep -hE 'NET_OK|NET_FAILED' $F || grep -h 'NET beat' $F; } | tail -1)"; done | cut -c1-420; grep -hE "Exception|NullRef" docs/lan_${K}_*.log | sort | uniq -c | sort -rn | head -5
