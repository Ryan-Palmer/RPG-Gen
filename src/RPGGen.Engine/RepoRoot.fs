/// Where the repository is: the folder holding RPGGen.slnx. One home for the Eval and Server programs.
module RPGGen.Engine.RepoRoot

open System
open System.IO

/// The nearest folder at or above `directory` holding RPGGen.slnx (else the current directory).
[<TailCall>]
let rec find (directory: DirectoryInfo) =
    if File.Exists(Path.Combine(directory.FullName, "RPGGen.slnx")) then
        directory.FullName
    else
        match directory.Parent with
        | null -> Directory.GetCurrentDirectory()
        | parent -> find parent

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
