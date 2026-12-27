#!/usr/bin/env bash
# The rehearsal's stories (docs/design/rehearsal-test.md): two seeds in each of three worlds, three jobs of about 10 minutes in the GPU queue.
# Needs the coordinator's yes for the GPU. Usage: bash spikes/rehearsal/play.sh <label> <folder with RPGGen.Eval.exe> [first seed, 1]
set -u
label=$1; build=$2; first=${3:-1}
for world in bell greyhollow compass; do
  run="$label-$world-$first"
  bash /i/Repos/RPGGen/.run/gpu.sh "$run" "$build/RPGGen.Eval.exe" run "rehearsal-$world" --seeds 2 --from-seed "$first" --difficulty normal --label "$run" > ".run/$run.log" 2>&1 || { tail -20 ".run/$run.log"; exit 1; }
  folder=$(ls -d /i/Repos/RPGGen/evals/runs/*-"$run" | tail -1)
  # At once after each job: a story that failed, a hero dead, the same page again, a broken rule; then where the heroes stood.
  dotnet fsi spikes/rehearsal/alarm.fsx "$folder" | grep -E "LOG|==|!|BROKEN|SAME"
  dotnet fsi spikes/rehearsal/stuck.fsx "$folder" | grep places
done
