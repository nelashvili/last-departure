#!/bin/bash
# Render real conversation cameras and mux the matching source recordings.
set -euo pipefail
cd "$(dirname "$0")/../.."
work=$(mktemp -d "${TMPDIR:-/tmp}/veyra-ensemble.XXXXXX")
trap 'rm -rf "$work"' EXIT
export DEPARTURE_REEL="$work" DEPARTURE_REPORT="$PWD/Art/Ensemble/Walk" DEPARTURE_ENSEMBLE=1
Art/Actors/check-metal.sh
function encodeCastClip {
    ffmpeg -loglevel error -y -framerate 30 -i "$work/${1}_%04d.jpg" \
        -frames:v "$2" -an \
        -vf "scale=out_color_matrix=bt709,format=yuv420p" -colorspace bt709 \
        -c:v libx264 -preset veryfast -crf 16 "$work/$1.mp4"
    printf "file '%s.mp4'\n" "$1" >> "$work/clips.txt"
}
encodeCastClip ivo_Leads 212
encodeCastClip talla_Leads 237
encodeCastClip sava_Broker 64
encodeCastClip officer_Gate 65
encodeCastClip ryn_Ryn 125
encodeCastClip Courier 62
python3 Art/Actors/reel_audio.py "$work/voices.wav"
ffmpeg -loglevel error -y -f concat -safe 0 -i "$work/clips.txt" -i "$work/voices.wav" -i Art/Ensemble/Dialogue.vtt -map 0:v -map 1:a -map 2:0 -c:v copy -c:a aac -b:a 128k -c:s mov_text -metadata:s:s:0 language=eng -disposition:s:0 0 -movflags +faststart Art/Ensemble/Dialogue.mp4
python3 Art/Actors/preview.py --gallery-only
