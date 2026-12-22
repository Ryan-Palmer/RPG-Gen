#!/usr/bin/env bash
# replay.fsx against one arm's build, copied to .run/arm-head or .run/arm-new. Usage: replay.sh head|new requests|play
arm=.run/arm-$1
refs=(); for dll in FSharp.SystemTextJson FsToolkit.ErrorHandling Microsoft.Extensions.AI.Abstractions Microsoft.Extensions.AI Microsoft.Extensions.AI.OpenAI Microsoft.Agents.AI.Abstractions Microsoft.Agents.AI Microsoft.Agents.AI.OpenAI OpenAI System.ClientModel RPGGen.Core RPGGen.Engine RPGGen.Eval; do refs+=("-r:$arm/$dll.dll"); done
exec dotnet fsi --lib:"$arm" "${refs[@]}" spikes/untold-deaths-290/replay.fsx "$1" "$2"
