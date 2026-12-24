#!/bin/zsh
# Waits until no other program draws much, so that a timing means something. Usage: docs/gpu-quiet.sh [seconds to wait at most]. Prints the highest of six readings in percent.
end=$(( $(date +%s) + ${1:-60} ))
while true; do top=0; for i in 1 2 3 4 5 6; do u=$(ioreg -r -d 1 -c IOAccelerator | grep -oE '"Device Utilization %"=[0-9]+' | head -1 | cut -d= -f2); (( ${u:-0} > top )) && top=$u; sleep 0.5; done
  C=$(zsh "${0:A:h}/quiet.sh" 0); (( top < 35 && C < 150 )) && { echo "$top% graphics, $C% processor"; exit 0; }; (( $(date +%s) > end )) && { echo "$top% graphics, $C% processor BUSY"; exit 1; }; sleep 5; done
