#!/bin/bash
# Converts videos into HAP .mov files for VideoPlayback (KlakHap).
#
#   convert_to_hap.sh [--alpha | --quality] [--height N] [--fps N] <output dir> <input files…>
#   convert_to_hap.sh --test <output dir>        writes test_pattern.mov and test_alpha.mov
#
#   (default)   HAP        smallest, no alpha
#   --alpha     HAP Alpha  keeps the source's alpha (ProRes 4444, PNG sequences, WebM with alpha…)
#   --quality   HAP Q      better color for gradients and photos, about twice the size of HAP
#
# Audio is dropped. Width and height are rounded down to multiples of 4, which HAP requires.
# Requires ffmpeg built with the hap encoder (Homebrew's ffmpeg has it).
set -euo pipefail

FORMAT=hap
HEIGHT=""
FPS=""
TEST=0

while [[ $# -gt 0 ]]; do
  case "$1" in
    --alpha) FORMAT=hap_alpha; shift ;;
    --quality) FORMAT=hap_q; shift ;;
    --height) HEIGHT="$2"; shift 2 ;;
    --fps) FPS="$2"; shift 2 ;;
    --test) TEST=1; shift ;;
    -*) echo "Unknown option $1" >&2; exit 1 ;;
    *) break ;;
  esac
done

if [[ $# -lt 1 ]]; then
  sed -n 2,12p "$0" >&2
  exit 1
fi

OUT="$1"; shift
mkdir -p "$OUT"

# Scale (optional) then round both sides down to multiples of 4.
FILTER=""
[[ -n "$HEIGHT" ]] && FILTER="scale=-2:${HEIGHT},"
[[ -n "$FPS" ]] && FILTER="${FILTER}fps=${FPS},"
FILTER="${FILTER}scale=trunc(iw/4)*4:trunc(ih/4)*4"

encode() {
  local input_args=("${@:1:$#-2}")
  local format="${@: -2:1}"
  local output="${@: -1}"
  local pix=rgb0
  [[ "$format" == hap_alpha ]] && pix=rgba
  ffmpeg -hide_banner -loglevel error -y "${input_args[@]}" -an -vf "$FILTER,format=$pix" \
    -c:v hap -format "$format" -compressor snappy "$output"
  echo "$output ($(du -h "$output" | cut -f1))"
}

if [[ "$TEST" == 1 ]]; then
  # 8 s, 1920x1080, 30 fps. The seconds.frames counter shows the playhead, direction and cue points.
  FILTER="drawtext=text='%{eif\\:t\\:d}.%{eif\\:mod(n\\,30)\\:d\\:2}':fontsize=200:fontcolor=white:x=(w-tw)/2:y=(h-th)/2:box=1:boxcolor=black@0.6:boxborderw=40,$FILTER"
  encode -f lavfi -i "testsrc2=size=1920x1080:rate=30:duration=8" hap "$OUT/test_pattern.mov"

  # Transparent background with an orange box moving left to right over the 8 s.
  FILTER="format=rgba,colorchannelmixer=aa=0,drawtext=text='%{eif\\:t\\:d}':fontsize=200:fontcolor=white:box=1:boxcolor=orange:boxborderw=100:x=100+(w-500)*t/8:y=(h-th)/2,scale=trunc(iw/4)*4:trunc(ih/4)*4"
  encode -f lavfi -i "color=c=black:size=1920x1080:rate=30:duration=8" hap_alpha "$OUT/test_alpha.mov"
  exit 0
fi

for input in "$@"; do
  name="$(basename "${input%.*}")"
  encode -i "$input" "$FORMAT" "$OUT/$name.mov"
done
