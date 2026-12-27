#!/usr/bin/env bash
# The whole rehearsal of one build up to the readers (docs/design/rehearsal-test.md): build, play, check, count the acts, draw the readers' files.
# Needs the coordinator's yes for the GPU: about 35 minutes for six stories, 70 for twelve. From the root of a worktree, in the background:
#   bash spikes/rehearsal/go.sh <commit> <label> [6|12]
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
folders() { for name in ${1//,/ }; do ls -d "$runs"/*-"$name"; done; }
# The old stories must still be readable by this build, before any GPU minute is spent.
dotnet fsi spikes/rehearsal/acts.fsx $(folders "$old") > .run/acts-old.txt || { cat .run/acts-old.txt; echo "this build cannot read the old stories"; exit 1; }
echo "READY $(git rev-parse --short HEAD), $size stories, old: $(tail -1 .run/acts-old.txt)"
[ -n "${CHECK:-}" ] && exit 0
for first in $firsts; do bash spikes/rehearsal/play.sh "$label" .run/eval-new "$first"; done
echo "== acts, new"; dotnet fsi spikes/rehearsal/acts.fsx $(folders "${fresh#,}")
echo "== acts, old"; cat .run/acts-old.txt
echo "== the readers' files, three readers a story"
dotnet fsi spikes/rehearsal/sheets.fsx "$runs" "$reading" "${DRAW:-$RANDOM}" "${fresh#,}" "$old" ABC
echo "DRAWN $reading: commit its stories, key.json and batches.json before a reader starts"
