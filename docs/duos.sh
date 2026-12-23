#!/bin/zsh
# Usage: docs/duos.sh folder MapA MapB   Two maps side by side on one sheet (captures/duo_MapA.png).
cd "${0:A:h}/.." || exit 1
for m in $2 $3; do zsh docs/sheet.sh captures/$1 $m & done; wait
ffmpeg -v error -y -i captures/sheet_$2.png -i captures/sheet_$3.png -filter_complex "[0]scale=1000:-1[a];[1]scale=1000:-1[b];[a][b]hstack" captures/duo_$2.png
