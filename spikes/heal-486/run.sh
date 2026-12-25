#!/usr/bin/env bash
# bash spikes/heal-486/run.sh <build folder> <script> [args]: a script of this folder on a frozen build.
build=$(cygpath -am "$1"); script=$2; shift 2
refs=(); for d in "$build"/*.dll; do case $(basename "$d") in System.*|FSharp.Core.dll|Microsoft.AspNetCore*) ;; *) refs+=("-r:$d");; esac; done
exec dotnet fsi --lib:"$build" "${refs[@]}" "spikes/heal-486/$script" "$@"
