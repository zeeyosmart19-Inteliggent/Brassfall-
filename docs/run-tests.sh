#!/bin/zsh
# Usage: docs/run-tests.sh EditMode|PlayMode   Runs one suite with Unity directly and prints a short summary.
cd "${0:A:h}/.." || exit 1
U=/Applications/Unity/Hub/Editor/6000.6.0f1/Unity.app/Contents/MacOS/Unity
X="$PWD/docs/test-$1.xml"; L="$PWD/docs/test-$1.log"; rm -f "$X" "$L"
"$U" -batchmode -projectPath "$PWD/Brassfall" -runTests -testPlatform "$1" -testResults "$X" -logFile "$L" &
PID=$!; for i in {1..600}; do kill -0 $PID 2>/dev/null || break; sleep 1; done
if kill -0 $PID 2>/dev/null; then echo "$1 TIMEOUT after 600s, stopping"; kill $PID; fi
wait $PID; echo "$1 exit $?"
python3 - "$X" <<'PY'
import os,sys,xml.etree.ElementTree as E
p=sys.argv[1]
if not os.path.exists(p): print("NO REPORT")
else:
    c=list(E.parse(p).iter("test-case")); bad=[x for x in c if x.get("result")!="Passed"]; print(f"{len(c)-len(bad)}/{len(c)} passed")
    for x in bad: print("FAIL",x.get("name"),"|",(x.findtext(".//message") or "").strip()[:300])
PY
grep -hE "error CS|An error occurred while resolving|compiler errors" "$L" | sort -u | cut -c1-240 | head -20
