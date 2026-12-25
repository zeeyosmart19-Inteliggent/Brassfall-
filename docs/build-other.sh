#!/bin/zsh
# Usage: docs/build-other.sh Windows|Linux   Builds the game for that system into Builds/. Long: no time limit.
cd "${0:A:h}/.." || exit 1
U=/Applications/Unity/Hub/Editor/6000.6.0f1/Unity.app/Contents/MacOS/Unity; L="$PWD/docs/build_$1.log"
nice -n 5 "$U" -batchmode -projectPath "$PWD/Brassfall" -executeMethod Brassfall.Editor.BuildTool.$1 -logFile "$L"; R=$?
echo "$1 exit $R"; grep -hE "BUILD_|error CS|Shader error" "$L" | sort -u | cut -c1-240 | head -12; exit $R
