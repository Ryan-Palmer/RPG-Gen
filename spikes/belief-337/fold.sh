#!/usr/bin/env bash
build=$1; shift; refs=(); for d in $build/*.dll; do case $(basename "$d") in System.*|FSharp.Core.dll|Microsoft.AspNetCore*) ;; *) refs+=("-r:$d");; esac; done
exec dotnet fsi --lib:$build "${refs[@]}" spikes/belief-337/fold.fsx "$@"
