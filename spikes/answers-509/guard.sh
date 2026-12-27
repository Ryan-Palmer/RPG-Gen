#!/usr/bin/env bash
# #509, mark 4: six entries in the graphics card's queue, about 32 minutes in all. Run only on the coordinator's word.
# g-new is the merged branch; g-head is the same tree with v2's Interpret.fs, so the strike question is never asked.
cd "$(dirname "$0")/../.." || exit 1
for set in strikes-blind main adversarial; do
  flag=(--set "$set"); [ "$set" = main ] && flag=()
  for arm in head new; do
    bash /i/Repos/RPGGen/.run/gpu.sh "509-guard-$arm" "./.run/g-$arm/RPGGen.Eval.exe" labelled "${flag[@]}" --repeats 3 --label "509-guard-$arm-$set" > ".run/guard-$arm-$set.log" 2>&1 || echo "FAILED $arm $set"
  done
done
