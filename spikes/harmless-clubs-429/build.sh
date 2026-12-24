#!/usr/bin/env bash
# Runs a script of this folder on one build: bash build.sh <copy of an Eval bin folder> <script> [args...]
here=$(dirname "$0"); build=$1; script=$2; shift 2
refs=(); for name in FSharp.SystemTextJson FsToolkit.ErrorHandling Microsoft.Extensions.AI.Abstractions Microsoft.Extensions.AI \
  Microsoft.Extensions.AI.OpenAI Microsoft.Agents.AI.Abstractions Microsoft.Agents.AI Microsoft.Agents.AI.OpenAI OpenAI \
  System.ClientModel RPGGen.Core RPGGen.Engine RPGGen.Eval; do refs+=("-r:$(cygpath -m "$(realpath "$build")")/$name.dll"); done
exec dotnet fsi "${refs[@]}" "$here/$script" "$@"
