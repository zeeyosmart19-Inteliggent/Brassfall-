#!/bin/zsh
# Compares play with screen sync with and without the frame controller, about 30 s a run. Usage: docs/keeper.sh [map] [seconds to wait for a quiet Mac]
cd "${0:A:h}/.." || exit 1
for a in "-bfNoKeeper" "" "-bfNoKeeper -bfQueue 1" "-bfNoKeeper -bfPace 60"; do
  Q=$(zsh docs/gpu-quiet.sh ${2:-30}) && B=quiet || B="NOT QUIET ($Q)"
  zsh docs/smoke.sh -bfMap ${1:-DrydockNine} -bfSync -bfSmokeTime 10 ${=a} >/dev/null; A=$(zsh docs/gpu-quiet.sh 0) || B="NOT QUIET after ($A)"
  echo "[$B] ${a:-keeper}: $(grep -hoE 'frames=.*smallest=[0-9.]+' docs/player.log)"; grep -h '^KEEPER' docs/player.log | head -8; grep -hc Exception docs/player.log
done
