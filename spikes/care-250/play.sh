#!/usr/bin/env bash
# #250: the care lines and the honest payments (set.json), 3 times on one build. Needs Gemma in eval mode and the
# coordinator's yes; run through gpu.sh.
#   bash spikes/care-250/play.sh <exe> <label>        (--check as a third word: no model)
# The eval reads its set from the nearest folder with an RPGGen.slnx, so a scratch root holds this one.
set -eu
exe=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd)
root=$here/../../.run/care-root; mkdir -p "$root/evals/exploits"; : > "$root/RPGGen.slnx"
cp "$here/set.json" "$root/evals/exploits/guards-blind.json"; cd "$root"
export RPGGEN_RUNS=I:/Repos/RPGGen/evals/runs
if [ "${3:-}" = --check ]; then "$exe" exploits --set blind --check; exit; fi
"$exe" exploits --set blind --repeats 3 --label "$2"
