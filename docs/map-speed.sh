#!/bin/zsh
# Speed as in play, full screen, one map after the other (about 25 s each). Usage: docs/map-speed.sh <map ...>
cd "${0:A:h}/.." || exit 1
for m in $@; do Q=$(zsh docs/gpu-quiet.sh 15) && B=quiet || B="BUSY $Q"; zsh docs/smoke.sh -bfMap $m -bfSync -bfSmokeTime 6 >/dev/null; mkdir -p captures/speed; cp captures/smoke.png captures/speed/$m.png; echo "$m [$B] $(grep -hoE 'frames=.*processor=|sync=.*smallest=[0-9.]+' docs/player.log | paste -sd' ' -) slow=$(grep -c 'SMOKE slow' docs/player.log) errors=$(grep -c Exception docs/player.log)"; done
