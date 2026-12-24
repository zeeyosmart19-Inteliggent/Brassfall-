#!/bin/zsh
# Tests, build and both picture tours in a row. If the close-up tour stands still, it writes what the game is doing to docs/freeze.txt.
cd "${0:A:h}/.." || exit 1; rm -f docs/freeze.txt
for m in EditMode PlayMode; do zsh docs/run-tests.sh $m | tail -4; done
zsh docs/run-method.sh Brassfall.Editor.BuildTool.MacDevelopment build | tail -2; grep -hE 'SOUNDS_OK|error CS' docs/build.log | sort -u | head -5
TOUR_NAME=close zsh docs/tour.sh -bfClose & T=$!; sleep 30; last=0; still=0
while kill -0 $T 2>/dev/null; do sleep 5; n=$(ls captures/close | wc -l); (( n == last )) && (( still += 5 )) || still=0; last=$n; if (( still == 30 )); then P=$(pgrep -nf 'Brassfall.*-bfClose'); [[ -n $P ]] && { ps -o pcpu,state -p $P; sample $P 2 -file docs/freeze.txt >/dev/null 2>&1; echo "STOOD STILL at $n pictures"; }; fi; done; wait $T
TOUR_NAME=keys zsh docs/tour.sh -bfKeys; grep -h '^KEYS' docs/keys.log | grep -vc ' ok '; grep -h '^KEYS' docs/keys.log | grep -v ' ok '; ls captures/close | wc -l
