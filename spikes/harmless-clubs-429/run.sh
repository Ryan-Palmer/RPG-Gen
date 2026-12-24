#!/usr/bin/env bash
# The replay of #429. NEEDS THE GPU, approved by the coordinator: 40 minutes at most, eval mode, two at once.
#   bash run.sh <head build> <new build> <runs> <out folder>
here=$(dirname "$0"); head=$1; new=$2; runs=$3; out=$4; mkdir -p "$out"
play() { bash /i/Repos/RPGGen/.run/gpu.sh 429 bash "$here/build.sh" "$1" play.fsx "$runs" "$here/pages.tsv" "$3" "$out/$2-$3.jsonl" < /dev/null > "$out/$2-$3.log" 2>&1; }
play "$head" head 1 & one=$!
play "$new" new 1 & two=$!
until [ -s "$out/head-1.jsonl" ] && [ -s "$out/new-1.jsonl" ]; do kill -0 $one 2>/dev/null || kill -0 $two 2>/dev/null || { echo "both ended with no page"; exit 1; }; sleep 2; done
start=$(date +%s); before=$(cat "$out"/*-1.jsonl | wc -l); echo "both write since $(date +%H:%M:%S)"
while [ $(($(date +%s) - start)) -lt 600 ] && { kill -0 $one 2>/dev/null || kill -0 $two 2>/dev/null; }; do sleep 5; done
spent=$(($(date +%s) - start)); written=$(($(cat "$out"/*-1.jsonl | wc -l) - before)); whole=$((spent * 440 / (written > 0 ? written : 1)))
echo "$written pages in $spent s: 440 would take $whole s"
wait $one $two
if [ $whole -gt 2400 ]; then echo "over 40 minutes: no second play"; else play "$head" head 2 & play "$new" new 2 & wait; fi
echo "ended $(date +%H:%M:%S), $(($(date +%s) - start)) s"
