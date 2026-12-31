#!/usr/bin/env bash
# One build for each arm: .run/there-<arm>/bin holds a copy of the Eval's bin. Lays the scripts beside it, so that both arms run the same ones.
#   bash spikes/there-line/arms.sh   (from the root of the worktree)
for arm in head new; do
  mkdir -p .run/there-$arm/story-bugs .run/there-$arm/there-line
  sed "s#\.\./src/RPGGen.Eval/bin/Debug/net11.0/#bin/#" spikes/refs.fsx > .run/there-$arm/refs.fsx
  cp spikes/story-bugs/saved.fsx .run/there-$arm/story-bugs/; cp spikes/there-line/run.fsx .run/there-$arm/there-line/
done
