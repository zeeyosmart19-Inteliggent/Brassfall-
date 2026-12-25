#!/bin/zsh
# Aiming pictures with different elbows. Usage: elbow.sh x,y,z,bend,slim...   Pictures: captures/elbow<n>
cd "${0:A:h}/.." || exit 1; n=0; ONLY=${ONLY:-tallis_t4,varrow_p12,merrow_field,corvane_ar1,ostrand_45}
for e in $@; do TOUR_W=1280 TOUR_H=720 TOUR_NAME=elbow$n zsh docs/tour.sh -bfHands -bfOnly $ONLY -bfElbow $e > /dev/null & (( ++n % 2 )) || wait; done; wait; for i in {0..$((n - 1))}; do echo "$i $(grep -h '^WRIST' docs/elbow$i.log | tr '\n' ' ')"; done
