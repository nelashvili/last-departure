#!/bin/bash
# viewmodel-only capture pass: ./run_vm.sh <prefix> (shots land in Captures/vm/)
cd "$(dirname "$0")"
mkdir -p Captures/vm
APP=$(ls -d Build/CombatLab.app/Contents/MacOS/* | head -1)
COMBAT_LAB="$PWD/Captures/vm" COMBAT_VM="${1:-after_}" "$APP" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -logFile "$PWD/Captures/vm/player.log"
grep -E "LAB |Exception|Error|error" Captures/vm/player.log | grep -v "^LAB bark\|LAB shot" | head -40
