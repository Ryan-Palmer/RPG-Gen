#!/usr/bin/env bash
# The whole rehearsal of one build up to the readers (docs/design/rehearsal-test.md): build, play, check, count the acts, draw the readers' files.
# Needs the coordinator's yes for the GPU: about 35 minutes for six stories, 70 for twelve. From the root of a worktree, in the background:
#   bash spikes/rehearsal/go.sh <commit> <label> [6|12]
#   EVENTS=1 bash spikes/rehearsal/go.sh ...       also plays six 36-page event stories (docs/design/way-on.md) in the other lane, about 55 minutes: the measure for acts that end
#   UNSEEN="5 6 7" EVENTS=1 bash ...               also plays the event stories from seeds that no change was tuned on: for acts that end
#   BESIDE=<label> bash ...                        the readers get the six short and the six event stories of an earlier label as the old side, and the new event stories too
#   CHECK=1 bash spikes/rehearsal/go.sh ...        builds and stops before the first story: no GPU
# The build is its own worktree, .run/build-<label>, so nothing that lands meanwhile changes it.
set -eu
commit=$1; label=$2; size=${3:-6}
case $size in 6) firsts="1";; 12) firsts="1 3";; *) echo "6 or 12 stories"; exit 2;; esac
root=$(pwd -W 2>/dev/null || pwd); runs=I:/Repos/RPGGen/evals/runs; build=.run/build-$label; reading=$root/.run/$label
[ -e "$reading/key.json" ] && { echo "$reading is drawn already: take another label"; exit 2; }
ls -d "$runs"/*-"$label"-* >/dev/null 2>&1 && { echo "runs with the label $label exist: take another"; exit 2; }
[ -d "$build" ] || git worktree add --quiet --detach "$build" "$commit" 2>/dev/null
[ "$(git -C "$build" rev-parse HEAD)" = "$(git rev-parse "$commit^{commit}")" ] || { echo "$build holds another commit"; exit 2; }
cd "$build"
# The stories and the players must be those of 25 December.
git diff --quiet af8092658 HEAD -- evals/scenarios/rehearsal-bell evals/scenarios/rehearsal-greyhollow evals/scenarios/rehearsal-compass || { echo "the frozen sets have changed"; exit 2; }
# The players' words were compared by hand up to 5d850e9f2: the curious and the cooperative one are those of 25 December.
git diff --quiet 5d850e9f2 HEAD -- src/RPGGen.Eval/EvalPrompts.fs || { git diff 5d850e9f2 HEAD -- src/RPGGen.Eval/EvalPrompts.fs; echo "the players' prompts have changed: compare the curious and the cooperative one by hand"; exit 2; }
# This script's own helpers, whatever the build has: its DLLs read its pages.
mkdir -p .run; rm -rf spikes/rehearsal; cp -r "$root/spikes/rehearsal" spikes/rehearsal
dotnet build src/RPGGen.Eval 2>&1 | tail -3
dotnet build src/RPGGen.Eval -o .run/eval-new 2>&1 | grep -E "error|Error"
test -f .run/eval-new/RPGGen.Eval.exe
fresh=; old=
for first in $firsts; do for world in bell greyhollow compass; do
  fresh="$fresh,$label-$world-$first"
done; done
old=rehearsal-bell,rehearsal-greyhollow,rehearsal-compass,rehearsal-bell-3,rehearsal-greyhollow-3,rehearsal-compass-3
if [ -n "${BESIDE:-}" ]; then
  [ -n "${EVENTS:-}" ] || { echo "BESIDE needs EVENTS=1"; exit 2; }
  git diff --quiet a90a31aad HEAD -- evals/scenarios/event-469-bell evals/scenarios/event-469-compass || { echo "the event stories' sets have changed"; exit 2; }
  long() { for world in bell compass; do for seed in 1 2 3; do printf ',%s-event-%s-%s' "$1" "$world" "$seed"; done; done; }
  fresh="$fresh$(long "$label")"; old="$BESIDE-bell-1,$BESIDE-greyhollow-1,$BESIDE-compass-1$(long "$BESIDE")"
fi
folders() { for name in ${1//,/ }; do ls -d "$runs"/*-"$name"; done; }
# Every script must run on this build and read the old stories, before any GPU minute is spent: play.sh pipes them through grep.
one=$(folders rehearsal-bell)
for script in alarm stuck; do dotnet fsi "spikes/rehearsal/$script.fsx" "$one" > ".run/$script.txt" 2>&1 || { tail -20 ".run/$script.txt"; echo "$script.fsx does not run on this build"; exit 1; }; done
grep -q "24 turn pages" .run/alarm.txt && grep -q places .run/stuck.txt || { echo "the checks read nothing"; exit 1; }
rm -rf .run/try; dotnet fsi spikes/rehearsal/sheets.fsx "$runs" .run/try 1 435-last-bell-1,435-last-greyhollow-1,435-last-compass-1 "$old" ABC > .run/sheets.txt 2>&1 || { tail -20 .run/sheets.txt; echo "sheets.fsx does not run on this build"; exit 1; }
dotnet fsi spikes/rehearsal/acts.fsx $(folders "$old") > .run/acts-old.txt || { cat .run/acts-old.txt; echo "this build cannot read the old stories"; exit 1; }
echo "READY $(git rev-parse --short HEAD), $size stories, old: $(tail -1 .run/acts-old.txt)"
[ -n "${CHECK:-}" ] && exit 0
# The old twelve were played in eval mode. The switch (dev.ps1 mode eval) is the coordinator's, not this script's.
lms ps | grep gemma-4-26b | grep -q 24576 || { lms ps; echo "Gemma is not in eval mode: nothing played"; exit 3; }
others=
if [ -n "${EVENTS:-}" ]; then
  # One story a job, so that both lanes stay full. A story that fails does not stop the others.
  events() { for story in "${@:2}"; do
      run="$label-$1-${story/ /-}"
      bash /i/Repos/RPGGen/.run/gpu.sh "$run" .run/eval-new/RPGGen.Eval.exe run "event-469-${story% *}" --seeds 1 --from-seed "${story#* }" --difficulty normal --label "$run" > ".run/$run.log" 2>&1 || { echo "FAILED $run"; tail -5 ".run/$run.log"; }
    done; }
  events event "bell 1" "compass 1" "bell 2" "compass 2" "bell 3" "compass 3" & others=$!
  if [ -n "${UNSEEN:-}" ]; then
    more=(); for seed in $UNSEEN; do more+=("bell $seed" "compass $seed"); done
    events unseen "${more[@]}" & others="$others $!"
  fi
fi
for first in $firsts; do bash spikes/rehearsal/play.sh "$label" .run/eval-new "$first"; done
[ -z "$others" ] || { wait $others; echo "== acts, the event stories"; dotnet fsi spikes/rehearsal/acts.fsx $(ls -d "$runs"/*-"$label"-event-*); }
[ -z "${UNSEEN:-}" ] || { echo "== acts, the unseen event stories"; dotnet fsi spikes/rehearsal/acts.fsx $(ls -d "$runs"/*-"$label"-unseen-*); }
for folder in $(folders "${fresh#,}"); do grep -qE '"Mode": *"eval"' "$folder/settings.json" || { echo "$folder was not played in eval mode"; exit 1; }; done
draw=${DRAW:-$RANDOM}
echo "== acts, new"; dotnet fsi spikes/rehearsal/acts.fsx $(folders "${fresh#,}")
echo "== acts, old"; cat .run/acts-old.txt
echo "== the readers' files, three readers a story"
dotnet fsi spikes/rehearsal/sheets.fsx "$runs" "$reading" "$draw" "${fresh#,}" "$old" ABC
echo "DRAWN $reading, draw number $draw: commit its stories, key.json and batches.json before a reader starts"
