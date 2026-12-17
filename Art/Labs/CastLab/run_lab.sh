#!/bin/bash
cd "$(dirname "$0")"
defaults write com.lab.castlab NSAppSleepDisabled -bool YES
APP=$(ls -d Build/CastLab.app/Contents/MacOS/* | head -1)
CAST_LAB="$PWD/Captures" "$APP" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -logFile "$PWD/Captures/player.log"
grep -E "LAB |Exception|Error|error" Captures/player.log | head -80
