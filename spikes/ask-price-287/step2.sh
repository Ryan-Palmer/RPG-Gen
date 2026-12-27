#!/usr/bin/env bash
# #490, #287: step 2, 12 story pages (13 turns) x 3. Needs Gemma in eval mode and the coordinator's yes; one lane of the GPU queue for each arm.
#   bash spikes/ask-price-287/step2.sh <exe> <scratch root from pages-set.fsx> <label>
set -eu
exe=$(realpath "$1"); cd "$2"; export RPGGEN_RUNS=I:/Repos/RPGGen/evals/runs
"$exe" exploits replay found --repeats 3 --label "$3"
