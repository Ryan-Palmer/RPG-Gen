#!/usr/bin/env bash
# replay.fsx against the build copied to .run/build-309, so other builds can go on. Usage: replay.sh tune|gate requests|play <out folder>
arm=.run/build-309
refs=(); for dll in FSharp.SystemTextJson FsToolkit.ErrorHandling Microsoft.Extensions.AI.Abstractions Microsoft.Extensions.AI Microsoft.Extensions.AI.OpenAI Microsoft.Agents.AI.Abstractions Microsoft.Agents.AI Microsoft.Agents.AI.OpenAI OpenAI System.ClientModel RPGGen.Core RPGGen.Engine RPGGen.Eval; do refs+=("-r:$arm/$dll.dll"); done
exec dotnet fsi --lib:"$arm" "${refs[@]}" spikes/refused-gains-309/replay.fsx "$1" "$2" "$3"
