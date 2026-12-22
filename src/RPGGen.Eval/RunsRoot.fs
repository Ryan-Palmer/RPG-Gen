/// Where eval runs live (#202). A run written inside a session's worktree was lost when the worktree was removed
/// (`evals/runs` is ignored), so every run goes to `evals/runs` of the main checkout instead. `RPGGEN_RUNS`
/// overrides the folder. A run named but not found there is still looked up in the local `evals/runs`, so runs made
/// before #202 stay readable from their own worktree.
module RPGGen.Eval.RunsRoot

open System
open System.IO

/// The main checkout of a worktree, from the text of its `.git` file ("gitdir: <main>/.git/worktrees/<name>").
/// None for anything else (a main checkout has a `.git` folder, not a file).
let mainCheckout (gitFile: string) =
    gitFile.Split('\n')
    |> Array.tryPick (fun line ->
        let line = line.Trim()

        if line.StartsWith("gitdir:", StringComparison.Ordinal) then
            Some(line.Substring("gitdir:".Length).Trim())
        else
            None)
    |> Option.bind (fun gitDir ->
        let worktrees = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator gitDir) |> Option.ofObj

        worktrees
        |> Option.filter (fun folder -> Path.GetFileName folder = "worktrees")
        |> Option.bind (Path.GetDirectoryName >> Option.ofObj)
        |> Option.filter (fun folder -> Path.GetFileName folder = ".git")
        |> Option.bind (Path.GetDirectoryName >> Option.ofObj))

/// The main checkout `repoRoot` belongs to: itself, unless it is a worktree.
let checkout (repoRoot: string) =
    let gitFile = Path.Combine(repoRoot, ".git")

    if File.Exists gitFile then
        mainCheckout (File.ReadAllText gitFile) |> Option.defaultValue repoRoot
    else
        repoRoot

/// The folder runs are written to: `RPGGEN_RUNS`, else `evals/runs` of the main checkout, else of `repoRoot`.
let folder (repoRoot: string) =
    match Environment.GetEnvironmentVariable "RPGGEN_RUNS" |> Option.ofObj with
    | Some path when path.Trim() <> "" -> path
    | _ -> Path.Combine(checkout repoRoot, "evals", "runs")

/// The local `evals/runs` of `repoRoot`, where runs made before #202 may still be.
let private local (repoRoot: string) = Path.Combine(repoRoot, "evals", "runs")

/// The folders a run is looked up in, in order: the shared one, then the local one (once, in the main checkout).
let searched (repoRoot: string) = [ folder repoRoot; local repoRoot ] |> List.distinct

/// A run by name: in the shared folder, else in the local one; the shared path when neither has it.
let find (repoRoot: string) (run: string) =
    let shared = Path.Combine(folder repoRoot, run)
    let here = Path.Combine(local repoRoot, run)

    if Directory.Exists shared || not (Directory.Exists here) then shared else here

/// The time stamp that starts a run's name and its report timestamps.
let stamp () = DateTime.Now.ToString("yyyyMMdd-HHmmss")

/// A new run's name: the time stamp, then the label.
let runId (label: string) = $"{stamp ()}-{label}"

/// A run named on the command line: a folder that exists as given, else the run by name (`find`).
let resolve (repoRoot: string) (run: string) = if Directory.Exists run then run else find repoRoot run
