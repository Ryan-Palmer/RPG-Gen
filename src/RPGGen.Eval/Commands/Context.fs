/// What every command shares: the repository root, running a command's task to an exit code, and a play script file.
module RPGGen.Eval.Context

open System
open System.IO
open RPGGen.Engine

let repoRoot = RepoRoot.find (DirectoryInfo(Directory.GetCurrentDirectory()))

/// A model guard that fired mid-run ends the command with exit 3.
let wait (work: Threading.Tasks.Task<int>) =
    try
        work.GetAwaiter().GetResult()
    with ModelGuard.ModelChanged message ->
        eprintfn "ERROR: %s" message
        3


/// A play script's inputs: one per line, blank lines skipped.
let scriptLines (file: string) =
    File.ReadAllLines file
    |> Array.map _.Trim()
    |> Array.filter (fun line -> line <> "")
    |> List.ofArray
