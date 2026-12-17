#!/bin/bash
# Build a seeded group and refresh the macOS casting board.
set -euo pipefail
cd "$(dirname "$0")/../.."
if [[ $# -ne 3 ]]; then
    echo 'Usage: Art/Actors/batch.sh PREFIX COUNT SEED' >&2
    exit 2
fi
if [[ ! "$2" =~ ^[0-9]+$ ]]; then
    echo "COUNT must be a positive integer" >&2
    exit 2
fi
py=.engine/music/bin/python
"$py" Art/Actors/cast.py generate --prefix "$1" --count "$2" --seed "$3"
ids=()
for ((i=0; i<10#$2; i++)); do
    printf -v id '%s_%03d' "$1" "$i"
    ids+=("$id")
done
"$py" Art/Actors/cast.py build "${ids[@]}"
DEPARTURE_OUTPUT='../Last Departure - Chapter One.app' .engine/run-editor Observatory.IntroBuild
"$py" Art/Actors/preview.py
