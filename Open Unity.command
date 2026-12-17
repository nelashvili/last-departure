#!/bin/bash
cd "$(dirname "$0")" || exit 1
editor=$(find "$PWD/.engine/UnityLocal" -name Unity.app -print -quit)
open -a "$editor" --args -projectPath "$PWD/Veyra"
