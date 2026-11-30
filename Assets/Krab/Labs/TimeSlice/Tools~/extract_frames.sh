#!/bin/bash
# Turns a fixed-camera clip (a time-lapse, or AI clips joined in order) into an evenly spaced PNG sequence for TimeSlice.
#
#   extract_frames.sh <output set dir> <count> <width> <input files…>   000.png … in time order
#   extract_frames.sh <output set dir> <count> <width> --test            a sky that turns from day to night
#
# Inputs are joined in the given order. Width and height are rounded down to multiples of 4. Requires ffmpeg.
# FORMAT=jpg writes JPEG instead of PNG (smaller and faster to load for long sets).
set -euo pipefail

if [ $# -lt 4 ]; then
    echo "usage: $0 <output set dir> <count> <width> <input files…> | --test" >&2
    exit 1
fi

OUT=$1
COUNT=$2
WIDTH=$(( $3 / 4 * 4 ))
shift 3

mkdir -p "$OUT"
EXT=${FORMAT:-png}
rm -f "$OUT"/[0-9][0-9][0-9].png "$OUT"/[0-9][0-9][0-9].jpg

if [ "$1" = "--test" ]; then
    HEIGHT=$(( WIDTH * 9 / 16 / 4 * 4 ))
    for (( i = 0; i < COUNT; i++ )); do
        # Sky fades from day blue to night navy; a dark skyline stays put so the slices line up.
        t=$(awk -v i="$i" -v n="$COUNT" 'BEGIN { printf "%.3f", (n > 1) ? i / (n - 1) : 0 }')
        top=$(awk -v t="$t" 'BEGIN { printf "0x%02X%02X%02X", 90*(1-t)+8*t, 160*(1-t)+12*t, 230*(1-t)+40*t }')
        bottom=$(awk -v t="$t" 'BEGIN { printf "0x%02X%02X%02X", 250*(1-t)+60*t, 200*(1-t)+40*t, 150*(1-t)+90*t }')
        ffmpeg -v error -y -f lavfi -i "gradients=s=${WIDTH}x${HEIGHT}:c0=${top}:c1=${bottom}:x0=0:y0=0:x1=0:y1=${HEIGHT}:d=1" \
            -vf "drawbox=x=0:y=ih*0.7:w=iw:h=ih*0.3:color=0x101418:t=fill,drawbox=x=iw*0.1:y=ih*0.45:w=iw*0.12:h=ih*0.3:color=0x101418:t=fill,drawbox=x=iw*0.55:y=ih*0.35:w=iw*0.08:h=ih*0.4:color=0x101418:t=fill,drawbox=x=iw*0.75:y=ih*0.5:w=iw*0.15:h=ih*0.25:color=0x101418:t=fill" \
            -frames:v 1 "$OUT/$(printf '%03d' "$i").png"
    done
    echo "Wrote $COUNT test frames (${WIDTH}x${HEIGHT}) to $OUT"
    exit 0
fi

LIST=$(mktemp)
trap 'rm -f "$LIST"' EXIT
DURATION=0
for f in "$@"; do
    printf "file '%s'\n" "$(cd "$(dirname "$f")" && pwd)/$(basename "$f")" >> "$LIST"
    d=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$f")
    DURATION=$(awk -v a="$DURATION" -v b="$d" 'BEGIN { print a + b }')
done

# Sample at count / duration fps so the frames spread over the whole clip.
RATE=$(awk -v n="$COUNT" -v d="$DURATION" 'BEGIN { printf "%.6f", n / d }')
ffmpeg -v error -y -f concat -safe 0 -i "$LIST" \
    -vf "fps=${RATE},scale=${WIDTH}:-2:flags=lanczos,crop=iw/4*4:ih/4*4:0:0" \
    -frames:v "$COUNT" -start_number 0 -q:v 2 "$OUT/%03d.$EXT"
echo "Wrote $(ls "$OUT"/[0-9][0-9][0-9].$EXT | wc -l | tr -d ' ') frames to $OUT"
