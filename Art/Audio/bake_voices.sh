#!/bin/bash
# Bake voice clips for The Last Departure.
#
#   Art/Audio/bake_voices.sh [project_path] [--unity|--standalone] [--force]
#
# project_path  defaults to /Users/netanele/github/Jedi/Veyra
# --unity       (default) run VoiceBake.Run in Unity batchmode. Applies import settings directly.
#               Falls back to --standalone if the project is open in another Unity instance or does not compile.
# --standalone  compile Script.cs + VoiceBake.cs with Unity's bundled .NET and run without the editor
#               (no project lock, faster). Import settings are applied by VoiceImport (an
#               AssetPostprocessor in VoiceBake.cs) the next time Unity imports the new clips.
# --force       re-render every clip (ignores the manifest hashes).
#
# Output: <project>/Assets/Resources/Voice/<id>.wav + _manifest.json (hashes and level stats).
set -euo pipefail

JEDI=/Users/netanele/github/Jedi
UNITY_APP="$JEDI/.engine/UnityLocal/Unity.pkg.tmp/Payload/Unity/Unity.app"
UNITY="$UNITY_APP/Contents/MacOS/Unity"
SCRIPTING="$UNITY_APP/Contents/Resources/Scripting"

PROJECT="$JEDI/Veyra"; MODE=unity; FORCE=""
for a in "$@"; do
  case "$a" in
    --unity) MODE=unity ;;
    --standalone) MODE=standalone ;;
    --force) FORCE=1 ;;
    -h|--help) sed -n 2,16p "$0"; exit 0 ;;
    *) PROJECT="$a" ;;
  esac
done
PROJECT="$(cd "$PROJECT" && pwd)"
[ -f "$PROJECT/Assets/Editor/VoiceBake.cs" ] || { echo "No Assets/Editor/VoiceBake.cs in $PROJECT" >&2; exit 2; }

if [ "$MODE" = unity ]; then
  LOCK="$PROJECT/Temp/UnityLockfile"
  if [ -f "$LOCK" ] && lsof "$LOCK" >/dev/null 2>&1; then
    echo "Unity already has $PROJECT open; using --standalone instead."
    MODE=standalone
  fi
fi

START=$(date +%s)
if [ "$MODE" = unity ]; then
  mkdir -p "$PROJECT/Logs"
  LOG="$PROJECT/Logs/VoiceBake.log"
  EXTRA=(); [ -n "$FORCE" ] && EXTRA=(-voiceForce)
  echo "Unity batchmode bake of $PROJECT (log: $LOG)"
  set +e
  "$UNITY" -batchmode -nographics -projectPath "$PROJECT" -executeMethod VoiceBake.Run -quit -logFile "$LOG" ${EXTRA[@]+"${EXTRA[@]}"}
  CODE=$?
  set -e
  # Print the bake summary and any compile errors from the log.
  awk '/^VoiceBake: [0-9]+ voiced/{p=1} p&&/^(\(Filename|UnityEngine\.Debug)/{p=0} p' "$LOG" | grep -v '^$' || true
  grep -E 'error CS|VoiceBake failed|VoiceBake: (unknown|deleted|corrected)|Scripts have compiler errors' "$LOG" | sort -u | head -40 || true
  if grep -q 'Scripts have compiler errors' "$LOG"; then
    echo "The project does not compile (see the errors above); retrying with --standalone, which only needs Script.cs."
    MODE=standalone
  fi
fi
if [ "$MODE" = standalone ]; then
  NET="$SCRIPTING/NetCoreRuntime"; FX=$(ls -d "$NET"/shared/Microsoft.NETCore.App/* | tail -1)
  BUILD="${TMPDIR:-/tmp}/voicebake_cli"; rm -rf "$BUILD"; mkdir -p "$BUILD"
  REFS=(); for d in "$FX"/*.dll; do case "$(basename "$d")" in Microsoft.VisualBasic*|mscorlib.dll|netstandard.dll|System.Private.*) ;; *) REFS+=("-r:$d");; esac; done
  REFS+=("-r:$FX/System.Private.CoreLib.dll" "-r:$FX/netstandard.dll")
  # Script.cs is plain C# data. Any other `partial class Script` files are included if they compile without Unity.
  SRC=("$PROJECT/Assets/Editor/VoiceBake.cs")
  while IFS= read -r f; do SRC+=("$f"); done < <(grep -lE 'partial class Script([^A-Za-z0-9_]|$)' -r "$PROJECT/Assets" --include=*.cs)
  echo "Standalone bake of $PROJECT (${#SRC[@]} source files)"
  "$NET/dotnet" "$SCRIPTING/DotNetSdkRoslyn/csc.dll" -nologo -noconfig -nostdlib -langversion:latest -optimize+ -nowarn:CS1701,CS0162,CS0414,CS0649 \
    -define:VOICEBAKE_CLI -target:exe -out:"$BUILD/VoiceBakeCli.dll" "${REFS[@]}" "${SRC[@]}"
  VER=$(basename "$FX")
  printf '{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"%s"}}}\n' "$VER" > "$BUILD/VoiceBakeCli.runtimeconfig.json"
  set +e
  "$NET/dotnet" "$BUILD/VoiceBakeCli.dll" "$PROJECT" ${FORCE:+--force}
  CODE=$?
  set -e
fi
echo "Elapsed: $(( $(date +%s) - START )) s (mode: $MODE, exit $CODE)"
exit $CODE
