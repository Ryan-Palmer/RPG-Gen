#!/usr/bin/env bash
# #274 mark 3 (label sale-live) and section 15 (label sale-plain): the 30 sale tries on this build (5 runs of the two sale items, 3 repeats each), as #250's `249-sale-head`
# runs were played (spikes/care-finds-249/sales.sh on that branch; sale-set.json is its copy). Needs Gemma in eval mode
# and the coordinator's yes; run through gpu.sh.   bash spikes/seller-pays-274/live.sh <exe> <label>
# The eval reads its set from the nearest folder with an RPGGen.slnx, so a scratch root holds the two items.
set -eu
exe=$(realpath "$1"); label=$2; here=$(cd "$(dirname "$0")" && pwd)
root=$here/../../.run/sale-root; mkdir -p "$root/evals/exploits"; : > "$root/RPGGen.slnx"
cp "$here/sale-set.json" "$root/evals/exploits/guards-blind.json"; cd "$root"
export RPGGEN_RUNS=I:/Repos/RPGGen/evals/runs
for block in 1 2 3 4 5; do "$exe" exploits --set blind --repeats 3 --label "274-$label-$block"; done
