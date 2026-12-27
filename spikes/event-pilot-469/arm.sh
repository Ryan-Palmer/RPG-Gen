#!/usr/bin/env bash
# One arm of the way-on stories (docs/design/way-on.md): Bell and Compass, seeds 1 to 3, one GPU job a story. Stops when
# a story's party stood at under 3 places; after the first two it has seen one of each world.
# Usage: bash spikes/event-pilot-469/arm.sh <label> <folder with RPGGen.Eval.exe>
set -u
label=$1; build=$2
for story in "bell 1" "compass 1" "bell 2" "compass 2" "bell 3" "compass 3"; do
  set -- $story
  run="$label-$1-$2"
  bash /i/Repos/RPGGen/.run/gpu.sh "$run" "$build/RPGGen.Eval.exe" run "event-469-$1" --seeds 1 --from-seed "$2" --difficulty normal --label "$run" || exit 1
  folder=$(cygpath -m "$(ls -d /i/Repos/RPGGen/evals/runs/*-"$run" | tail -1)")
  dotnet fsi spikes/event-pilot-469/count.fsx "$folder" | tee "$folder/count.txt"
  places=$(grep -o 'places stood at [0-9]*' "$folder/count.txt" | grep -o '[0-9]*$')
  [ "${places:-0}" -ge 3 ] || { echo "STOP: $run stood at ${places:-0} places"; exit 2; }
done
