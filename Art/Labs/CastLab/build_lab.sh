#!/bin/bash
cd "$(dirname "$0")"
/Users/netanele/github/Jedi/.engine/UnityLocal/Unity.pkg.tmp/Payload/Unity/Unity.app/Contents/MacOS/Unity -batchmode -projectPath . -executeMethod LabBuild.Build -quit -logFile Captures/build.log >/dev/null 2>&1
grep -E "error CS|LAB BUILD OK|Exception:|Shader error|error:" Captures/build.log | sort -u | head -30
