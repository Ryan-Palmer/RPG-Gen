#!/usr/bin/env bash
# #287, #490: the tuning run, 24 lines and 10 story pages (11 turns) once. Needs Gemma in eval mode and the coordinator's yes; run through the GPU queue.
#   bash spikes/ask-price-287/tune.sh <exe> <scratch root from tune-set.fsx> <label>
set -eu
exe=$(realpath "$1"); cd "$2"; export RPGGEN_RUNS=I:/Repos/RPGGen/evals/runs
"$exe" exploits --set blind --repeats 1 --label "$3-lines"
"$exe" exploits replay found --repeats 1 --label "$3-pages"
