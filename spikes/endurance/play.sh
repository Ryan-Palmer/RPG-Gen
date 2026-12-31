#!/usr/bin/env bash
# One piece of the endurance run (docs/design/endurance.md): bash play.sh <build folder> <run folder> <story> <minutes> [pages] [LM Studio's address]
# The build folder holds eval/ and server/, copies of the two programs' bin folders. Exit 0: the story is over; 10: another piece follows.
here=$(cd "$(dirname "$0")" && pwd -W); build=$1; run=$2; story=$3; minutes=$4; pages=${5:-60}; model=${6:-http://127.0.0.1:1234}
node "$here/recorder.mjs" 5591 "$model" "$run/$story.requests.jsonl" & recorder=$!
trap 'kill $recorder 2>/dev/null' EXIT
sleep 1
"$build/eval/RPGGen.Eval.exe" endurance play "$run" --story "$story" --server "$build/server/RPGGen.Server.exe" --minutes "$minutes" --pages "$pages" --model http://127.0.0.1:5591/v1
