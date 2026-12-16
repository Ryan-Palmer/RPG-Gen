/// Where the repository is: the folder holding RPGGen.slnx. One home for the Eval and Server programs.
module RPGGen.Engine.RepoRoot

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
