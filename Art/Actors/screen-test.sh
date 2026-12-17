#!/bin/bash
# Same fixed head turns and speech, captured with the current player's real rigs.
set -euo pipefail
cd "$(dirname "$0")/../.."
out="$PWD/Art/${TAKE_SET:-Performance}/${1:-After}/Frames"
mkdir -p "$out"
printf '%s\n' sava talla ivo officer ryn courier >"$out/ids.txt"
export DEPARTURE_CHECK="$out" DEPARTURE_PORTRAITS="$out" DEPARTURE_SCREEN_TEST=1
'Last Departure - Chapter One.app/Contents/MacOS/Last Departure' -batchmode -force-metal -logFile "$out/Takes.log" -screen-width 1440 -screen-height 810
grep -q 'PORTRAITS COMPLETE 6' "$out/Takes.log"
