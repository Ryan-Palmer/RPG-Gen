#!/usr/bin/env bash
refs=(); for d in .run/belief-build/*.dll; do case $(basename "$d") in System.*|FSharp.Core.dll|Microsoft.AspNetCore*) ;; *) refs+=("-r:$d");; esac; done
exec dotnet fsi --lib:.run/belief-build "${refs[@]}" spikes/belief-337/play.fsx "$@"
