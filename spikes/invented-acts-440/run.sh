#!/usr/bin/env bash
# Runs a script of this folder against a frozen build of RPGGen.Eval: run.sh <build folder> <script.fsx> [args...]
b=$1; script=$2; shift 2; refs=()
for d in FSharp.SystemTextJson FsToolkit.ErrorHandling Microsoft.Extensions.AI.Abstractions Microsoft.Extensions.AI Microsoft.Extensions.AI.OpenAI Microsoft.Agents.AI.Abstractions Microsoft.Agents.AI Microsoft.Agents.AI.OpenAI OpenAI System.ClientModel RPGGen.Core RPGGen.Engine RPGGen.Eval; do refs+=("-r:$b/$d.dll"); done
exec dotnet fsi --lib:"$b" "${refs[@]}" "$(dirname "$0")/$script" "$@"
