#!/bin/bash
# Offline after the first dependency and model data download.
set -euo pipefail
cd "$(dirname "$0")/../.."
tool="$PWD/.engine/humans"
mkdir -p "$tool/models"
npm install --prefix "$tool" --ignore-scripts --no-fund --no-audit ara3d@0.29.0
python3 Art/Actors/profiles.py
if [[ ! -x .engine/music/bin/python ]]; then
    python3 -m venv .engine/music
    .engine/music/bin/python -m pip install numpy
fi
if [[ ! -x .engine/sync/bin/python ]]; then
    python3.13 -m venv .engine/sync
    .engine/sync/bin/python -m pip install numpy pocketsphinx==5.1.1
fi
.engine/sync/bin/python Art/Actors/align.py
.engine/music/bin/python Art/Actors/speech.py
.engine/music/bin/python Art/Actors/cast.py build --force
