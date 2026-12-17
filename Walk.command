#!/bin/bash
cd "$(dirname "$0")" || exit 1
exec .engine/Godot.app/Contents/MacOS/Godot --path . --script walk.gd -- "$@"
