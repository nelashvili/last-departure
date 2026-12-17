#!/bin/bash
cd "$(dirname "$0")"
rm -f Captures/*.png.tmp
APP=$(ls -d Build/CombatLab.app/Contents/MacOS/* | head -1)
COMBAT_LAB="$PWD/Captures" "$APP" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -logFile "$PWD/Captures/player.log"
grep -E "LAB |Exception|Error" Captures/player.log | grep -v "^LAB bark" | head -80
