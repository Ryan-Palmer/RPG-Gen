#!/usr/bin/env bash
# Usage: SCRIPT=replay|table|worlds|fights bash spikes/simplify-362/run.sh <build folder> <out folder> <file listing run folders> [shards] [--show <key>]
# The build folder is a copy of src/RPGGen.Eval/bin/Debug/net11.0.
here=$(cd "$(dirname "$0")/../.." && pwd -W); build=$(cd "$1" && pwd -W); mkdir -p "$2"; out=$(cd "$2" && pwd -W); shards=${4:-12}; list=$(cd "$(dirname "$3")" && pwd -W)/$(basename "$3")
mkdir -p "$here/.run/s362"; shift; shift; shift; shift
sed "s|\.\./src/RPGGen.Eval/bin/Debug/net11.0|$build|" "$here/spikes/refs.fsx" > "$out/refs.fsx"
sed "s|#load \"../../.run/s362/refs.fsx\"|#load \"$out/refs.fsx\"|" "$here/spikes/simplify-362/${SCRIPT:-replay}.fsx" > "$out/replay.fsx"
for ((k = 0; k < shards; k++)); do dotnet fsi --optimize+ "$out/replay.fsx" --out "$out" --shard $k/$shards --runs "$list" "$@" > "$out/log-$k.txt" 2>&1 & done; wait
cat "$out"/shard-*.txt | sort > "$out/all.txt"; cat "$out"/log-*.txt | sort | uniq -c | sort -rn | head -20; wc -l "$out/all.txt"
# An empty run would "match" another empty run.
[ -s "$out/all.txt" ] || { echo "NOTHING WAS PLAYED"; exit 1; }
