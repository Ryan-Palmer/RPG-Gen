#!/usr/bin/env bash
# #380 step 1: one lane of two (eval mode). Each start is planned by every arm, five starts a turn, so the arms work under
# the same load, and a lane cut short leaves whole starts out. The 20 blind worlds (0 to 19) come first.
# plans.sh <1|2> <trees> <out folder> <minutes> [arms]   (<trees>/arm-<name>, each built; no plan starts after <minutes>)
trees=$2; out=$3; stop=$(($(date +%s) + $4 * 60)); mkdir -p "$out"
[ "$1" = 1 ] && blocks="0 5 20 25" || blocks="10 15 30 35"
for from in $blocks; do
  for arm in ${5:-head a b c}; do
    dotnet fsi "$trees/arm-$arm/spikes/first-mystery-380/plans.fsx" "$arm" "$out/$arm-$from.jsonl" "$from" $((from + 5)) "$stop" >>"$out/$arm.log" 2>&1
  done
done
echo "lane $1 done $(date +%H:%M:%S)"
