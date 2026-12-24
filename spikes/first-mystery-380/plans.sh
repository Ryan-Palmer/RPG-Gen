#!/usr/bin/env bash
# #380 step 1: three arms, two at a time (eval mode), ten starts a turn, so each arm works under the same load.
# plans.sh <head tree> <A tree> <B tree> <out folder> <minutes>   (each tree built; at most <minutes>, less the plan in hand)
declare -A tree=([head]=$1 [a]=$2 [b]=$3)
out=$4; stop=$(($(date +%s) + $5 * 60)); mkdir -p "$out"
turn() { dotnet fsi "${tree[$1]}/spikes/first-mystery-380/plans.fsx" "$1" "$out/$1-$2.jsonl" "$2" $(($2 + 10)) "$stop" >>"$out/$1.log" 2>&1; }
for pair in "head:0 a:0" "b:0 head:10" "a:10 b:10" "head:20 a:20" "b:20 head:30" "a:30 b:30"; do
  for one in $pair; do turn "${one%%:*}" "${one##*:}" & done
  wait
done
cat "$out"/{head,a,b}-*.jsonl | wc -l
