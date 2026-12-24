#!/usr/bin/env bash
# #276: the code check on the seen moments, then, only if every tie is the foretold one, the blind set, once.
# Usage (from a frozen build's folder): bash spikes/ties-276/blind.sh <seen moments.jsonl> <round 2's run> <runs folder>
set -e
if ls -d "$3"/*-276-blind >/dev/null 2>&1; then echo "the blind set has been run already"; exit 1; fi
dotnet fsi spikes/ties-276/pick.fsx "$1" 276-check
dotnet fsi spikes/ties-276/foretold.fsx "$2" "$(ls -d "$3"/*-276-check | tail -1)"
dotnet fsi spikes/ties-276/pick.fsx evals/ties/moments.jsonl 276-blind
