#!/usr/bin/env bash
refs=(); for d in .run/sends-build/*.dll; do case $(basename "$d") in System.*|FSharp.Core.dll|Microsoft.AspNetCore*) ;; *) refs+=("-r:$d");; esac; done
exec dotnet fsi --lib:.run/sends-build "${refs[@]}" spikes/lead-486/sends.fsx "$@"
