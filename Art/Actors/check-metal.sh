#!/bin/bash
# Run the existing macOS build without opening a window. Captures omit the HUD.
set -euo pipefail
cd "$(dirname "$0")/../.."
app="$PWD/Last Departure - Chapter One.app/Contents/MacOS/Last Departure"
output="${DEPARTURE_REPORT:-$PWD/Art/Wardrobe/Walk}"
mkdir -p "$output"
export DEPARTURE_WALK=1 DEPARTURE_QUICK=1 DEPARTURE_CHECK="$output" DEPARTURE_RUNS=4
"$app" -batchmode -force-metal -logFile "$output/Playthrough.log" -screen-width 1440 -screen-height 810
grep -q 'INTRO CHECK COMPLETE' "$output/Playthrough.log"
cp "$output/IvoRest.png" "$output/../Dealer.png"
cp "$output/talla_Leads.png" "$output/../Pilot.png"
