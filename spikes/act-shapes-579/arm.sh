#!/usr/bin/env bash
# Builds this checkout for one arm, so that several builds can write plans from the same script.
# Usage: bash spikes/act-shapes-579/arm.sh <arm>     then: dotnet fsi .run/579/<arm>/plans.fsx ...
set -e
here=.run/579/$1; mkdir -p "$here"
dotnet build src/RPGGen.Eval -o "$here/bin" </dev/null | grep -E "error|Warn|Elapsed"
sed "s#../src/RPGGen.Eval/bin/Debug/net11.0/#bin/#" spikes/refs.fsx > "$here/refs.fsx"
cp spikes/act-shapes-579/plans.fsx "$here/plans.fsx"
