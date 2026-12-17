#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/../.."
out="$PWD/Art/Hair/${1:-After}/Frames"
mkdir -p "$out"
printf '%s\n' sava talla ryn mira ref4 >"$out/ids.txt"
export DEPARTURE_CHECK="$out" DEPARTURE_PORTRAITS="$out" DEPARTURE_SCREEN_TEST=1 DEPARTURE_HAIR_TEST=1
'Last Departure - Chapter One.app/Contents/MacOS/Last Departure' -batchmode -force-metal -logFile "$out/Takes.log" -screen-width 1440 -screen-height 810
grep -q 'PORTRAITS COMPLETE 5' "$out/Takes.log"
if [[ "${1:-After}" == After ]]; then
    python3 - "$out/Takes.log" <<'PY'
from pathlib import Path
import re,sys
log=Path(sys.argv[1]).read_text()
movement=re.findall(r'HAIR (\w+) peak (\S+) final (\S+) peakMm (\S+) finalMm (\S+)',log)
assert {a[0] for a in movement}=={'talla','mira','sava','ref4'}
for key,*stats in movement:
    peak,final,maximum,end=map(float,stats)
    print(f'{key}   Max {peak:.1f}°    Max displacement {maximum:.1f} mm    End {end:.1f} mm')
    assert 0<peak<34 and 0<=final<peak*.5 and 5<maximum<180 and end<maximum*.45,key
PY
fi
