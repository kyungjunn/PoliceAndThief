#!/bin/bash
set -eu
cd "$(dirname "$0")"
bin="$PWD/Game/Classic.app/Contents/MacOS/ThiefTag"
test -x "$bin"
label=$1; base=$2; rounds=$3; shift 3
mkdir "$label"
for mode in "$@";do
  port=$((base+mode))
  for seat in h 1 2 3;do
    prefix="$PWD/$label/$mode-$seat"
    "$bin" -batchmode -nographics -balance "$port" "$seat" "$mode" "$rounds" "$prefix.csv" -logFile "$prefix.log" >/dev/null &
    if [ "$seat" = h ]; then sleep 2;fi
  done
  sleep 1
done
wait
grep -hE '^(START|END|COMPLETE|TIMEOUT)' "$label"/*-h.csv
