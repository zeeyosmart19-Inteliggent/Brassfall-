#!/bin/zsh
# Plays bot matches without drawing, six processes at once. Usage: docs/trials.sh <matches per process> [rounds to win] [seed]
# TRIAL_JOBS = "Mode:number ..." picks other jobs. A number ending in f swaps the ends the teams start at, to tell the map from the bots.
cd "${0:A:h}/.." || exit 1
N=${1:-4}; R=${2:-6}; S=${3:-1}; G="$PWD/Builds/${BF_BUILD:-Mac}/Brassfall.app/Contents/MacOS/Brassfall"; PIDS=(); find docs -name "trial_*.log" -delete
for J in ${=TRIAL_JOBS:-LastUnit:1 LastUnit:2f BreachCharge:1 BreachCharge:2f Crossfire:1 Crossfire:2f}; do M=${J%%:*}; I=${J##*:}; E=(); [[ $I = *f ]] && E=(-bfFlip); "$G" -batchmode -nographics -logFile "$PWD/docs/trial_${M}_$I.log" -bfTrial $N -bfSeed $((S * 10 + ${I%f})) -bfMode $M -bfRounds $R $E ${=TRIAL_ARGS} >/dev/null 2>&1 & PIDS+=($!); done
for i in {1..540}; do ALIVE=0; for P in $PIDS; do kill -0 $P 2>/dev/null && ALIVE=1; done; [ $ALIVE = 0 ] && break; sleep 1; done
for P in $PIDS; do kill -0 $P 2>/dev/null && { echo "TRIAL_TIMEOUT $P"; kill $P; }; done
for F in docs/trial_*.log; do echo "$(basename $F .log | cut -c7-) $(grep -h TRIAL_OK $F | sed 's/TRIAL_OK mode=[A-Za-z]* level=//')"; done | cut -c1-380; grep -hE "TRIAL stuck" docs/trial_*.log | head -12; grep -hE "Exception" docs/trial_*.log | sort | uniq -c | sort -rn | head -6
