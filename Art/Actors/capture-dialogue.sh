#!/bin/bash
# Render the two dialogue excerpts in Unity and mux the original voice lines.
set -euo pipefail
cd "$(dirname "$0")/../.."
work=$(mktemp -d "${TMPDIR:-/tmp}/veyra-dialogue.XXXXXX")
export DEPARTURE_REEL="$work"
echo "$work"
Art/Actors/check-metal.sh
function encodeExcerpt {
    ffmpeg -loglevel error -y -framerate 30 -i "$work/${1}_Leads_%04d.jpg" \
        -i "Veyra/Assets/Resources/Voice/${1}_open.wav" -t "$2" \
        -vf "scale=out_color_matrix=bt709,format=yuv420p" -colorspace bt709 \
        -c:v libx264 -preset veryfast -crf 16 -c:a aac -b:a 128k "$work/$1.mp4"
}
encodeExcerpt ivo 7.066667
encodeExcerpt talla 7.9
printf "file 'ivo.mp4'\nfile 'talla.mp4'\n" > "$work/clips.txt"
ffmpeg -loglevel error -y -f concat -safe 0 -i "$work/clips.txt" -i Art/Wardrobe/Dialogue.vtt -map 0:v -map 0:a -map 1:0 -c copy -c:s mov_text -metadata:s:s:0 language=eng -disposition:s:0 0 -movflags +faststart Art/Wardrobe/Dialogue.mp4
