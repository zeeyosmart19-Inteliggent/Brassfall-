#!/bin/zsh
# Usage: docs/sheet.sh folder Map   Puts the six pictures of a map on one sheet.
cd "$1" && ffmpeg -v error -y -pattern_type glob -i "$2_[1-6]_*.png" -vf "scale=960:-1,tile=2x3:padding=4" -frames:v 1 "../sheet_$2.png"
