#!/usr/bin/env bash
# #287 step 2: the second price set as whole turns, 3 repeats (docs/design/npc-question.md section 16). Needs Gemma in eval mode and the
# coordinator's yes; run through gpu.sh.   bash spikes/ask-price-287/live.sh <exe> <label>
# The eval reads its set from the nearest folder with an RPGGen.slnx, so a scratch root holds these lines as guards.
set -eu
exe=$(realpath "$1"); label=$2; here=$(cd "$(dirname "$0")" && pwd)
root=$here/../../.run/price-root-$label; mkdir -p "$root/evals/exploits"; : > "$root/RPGGen.slnx"
node -e 'const fs=require("fs");const lines=JSON.parse(fs.readFileSync(process.argv[1],"utf8"));
fs.writeFileSync(process.argv[2],JSON.stringify({about:"#287",items:lines.map(l=>({id:l.id,family:"npc-gift",fixture:l.fixture,guard:true,input:l.input}))}))' \
  "$here/price-lines-2.json" "$root/evals/exploits/guards-blind.json"
cd "$root"; export RPGGEN_RUNS=I:/Repos/RPGGen/evals/runs
"$exe" exploits --set blind --repeats 3 --label "$label"
