#!/bin/zsh
# Compares ways of handing frames to the screen on a copy of the game. Every run counts only if the Mac was quiet before and after it.
cd "${0:A:h}/.." || exit 1
for a in "-bfSync" "-bfSync -bfQueue 1" "-bfPace 60" "-bfPace 60 -bfQueue 1" "-bfSync -bfPreset 0" "-bfSync"; do for try in 1 2 3; do
  Q=$(zsh docs/gpu-quiet.sh 2400) || { echo "never quiet: $Q"; exit 1; }; SMOKE_BUILD=Timing zsh docs/smoke.sh -bfMap ${1:-DrydockNine} -bfSmokeTime 6 ${=a} >/dev/null; R="$a: $(grep -hoE 'frames=.* guns=[A-Za-z]*' docs/player.log)"
  A=$(zsh docs/gpu-quiet.sh 0) && { echo "$R"; break; } || echo "again, other programs were busy: $A"; done; done
