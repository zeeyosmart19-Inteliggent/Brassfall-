#!/bin/zsh
# Usage: docs/bake.sh KilnStreet,RedQuarry [outFolder]   Bakes bounced light, one Unity launch per map, then photographs the map.
cd "${0:A:h}/.." || exit 1; OUT=${2:-baked}; R=0
for m in ${(s:,:)1}; do S=Assets/Brassfall/Maps/$m.unity
  zsh docs/run-method.sh Brassfall.Editor.Batch.Run bake_$m -bfSteps LightBake.Run,Capture.Run -bfScene $S -captureScene $S -captureSize ${SIZE:-1920x1080} -captureOut "${CAP:-$PWD/captures}/$OUT" | grep -E "LIGHT_|exit|BATCH|TIMEOUT|error|Exception"
  grep -q LIGHT_OK docs/bake_$m.log || R=1
done; exit $R
