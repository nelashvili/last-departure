#!/bin/bash
cd "$(dirname "$0")"
/Users/netanele/github/Jedi/.engine/UnityLocal/Unity.pkg.tmp/Payload/Unity/Unity.app/Contents/MacOS/Unity -batchmode -projectPath . -executeMethod Portrait.Run -quit -logFile Captures/portrait.log >/dev/null 2>&1
grep -E "error CS|PORTRAIT OK|Exception|Shader error" Captures/portrait.log | sort -u | head -20
