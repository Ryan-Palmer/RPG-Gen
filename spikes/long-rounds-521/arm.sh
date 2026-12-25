#!/usr/bin/env bash
# #521: one arm, a seed at a time; no seed starts after 10 minutes. bash arm.sh <RPGGen.Eval.exe> <label>
mkdir -p evals/scenarios/rounds-four; cp evals/scenarios/rounds-4/a-four-*.json evals/scenarios/rounds-four/   # not committed
start=$SECONDS
for seed in 1 2 3; do
  [ $((SECONDS - start)) -gt 600 ] && { echo "stopped before seed $seed"; break; }
  "$1" run rounds-four --seeds 1 --from-seed $seed --label "521-$2-s$seed"
  echo "seed $seed done at $((SECONDS - start)) s"
done
