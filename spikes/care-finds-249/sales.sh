#!/usr/bin/env bash
# #250 section 14: the two sale items alone, 15 times on head and 15 on the new build, in 5 blocks of 3 repeats an arm,
# the arm that goes first swapped each block. Needs Gemma in eval mode and the coordinator's yes; run through gpu.sh.
#   bash spikes/care-finds-249/sales.sh <head exe> <new exe>        (--check as a third word: no model)
# The eval reads its set from the nearest folder with an RPGGen.slnx, so a scratch root holds the two items.
set -eu
head=$(realpath "$1"); new=$(realpath "$2"); here=$(cd "$(dirname "$0")" && pwd)
root=$here/../../.run/sale-root; mkdir -p "$root/evals/exploits"; : > "$root/RPGGen.slnx"
cp "$here/sale-set.json" "$root/evals/exploits/guards-blind.json"; cd "$root"
export RPGGEN_RUNS=I:/Repos/RPGGen/evals/runs
if [ "${3:-}" = --check ]; then "$head" exploits --set blind --check; "$new" exploits --set blind --check; exit; fi
play() { "$2" exploits --set blind --repeats 3 --label "249-sale-$1-$block"; }
for block in 1 2 3 4 5; do
  if [ $((block % 2)) = 1 ]; then play head "$head"; play new "$new"; else play new "$new"; play head "$head"; fi
done
