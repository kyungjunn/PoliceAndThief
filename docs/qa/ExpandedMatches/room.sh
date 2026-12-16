#!/bin/bash
# One 4-8 player room in a scratch copy. Never run two rendered rooms simultaneously.
set -euo pipefail
map=${1:-expanded_city}
route=$2
port=$3
mode=$4
id=$5
case "$map" in city|expanded_city) ;; *) exit 2;; esac
bin="$PWD/${6:-Game}/Classic.app/Contents/MacOS/ThiefTag"
test -x "$bin"
mkdir "$id"
echo "$(date) begin $id"
players=${7:-4}
police=${8:-1}
((players>=4 && players<=8 && police>=1 && 2*police<players)) || exit 2
seats=(h)
for ((i=1; i<players; i++)); do seats+=("$i"); done
pids=()
for seat in "${seats[@]}"; do
  args=(-batchmode -nographics)
  if [[ "$seat" == h && "$mode" == render ]]; then
    args=(-screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -force-metal)
  fi
  out="$PWD/$id/$seat"
  "$bin" "${args[@]}" -noaudio -balance "$port" "$seat" "$route" 1 "$out.csv" "$map" "$players" "$police" -logFile "$out.log" >"$out.stdout" 2>&1 &
  pids+=("$!")
  if [[ "$seat" == h ]]; then sleep 3; fi
done
for pid in "${pids[@]}"; do wait "$pid"; done
grep -hE '^(END|DISPLAY|START|TIMEOUT)' "$id"/h.csv
for seat in "${seats[@]}"; do grep -q '^END,' "$id/$seat.csv"; done
echo "$(date) complete $id"
