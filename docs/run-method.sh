#!/bin/zsh
# Usage: docs/run-method.sh Class.Method logname [extra args]   Runs one editor method in batch mode.
cd "${0:A:h}/.." || exit 1
U=/Applications/Unity/Hub/Editor/6000.6.0f1/Unity.app/Contents/MacOS/Unity; M=$1; L="$PWD/docs/$2.log"; shift 2; rm -f "$L"
"$U" -batchmode -projectPath "$PWD/Brassfall" -executeMethod "$M" -logFile "$L" "$@" & PID=$!
for i in {1..600}; do kill -0 $PID 2>/dev/null || break; sleep 1; done
if kill -0 $PID 2>/dev/null; then echo "TIMEOUT after 600s, stopping"; kill $PID; fi
wait $PID; echo "$M exit $?"; grep -hE "_OK|LIGHT_|MAP |CAPTURE_|BUILD_|error CS|Exception:|compiler errors" "$L" | sort -u | cut -c1-260 | head -14
! grep -q "compiler errors" "$L"
