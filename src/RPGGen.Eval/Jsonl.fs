/// Eval JSON lines files: one value per line, appended as a run goes and read back by the later steps.
module RPGGen.Eval.Jsonl

open System.IO
open FsToolkit.ErrorHandling
open RPGGen.Engine

/// Adds one value as a line.
let append (path: string) (value: 'T) = File.AppendAllText(path, Json.serialize value + "\n")

/// Every non-blank line of the file read as a `'T`; the first line that does not parse is the error, with its
/// number. The file must exist.
let read<'T> (path: string) =
    File.ReadAllLines path
    |> Array.toList
    |> List.filter (fun line -> line.Trim() <> "")
    |> List.mapi (fun index line ->
        Json.deserialize<'T> line |> Result.mapError (sprintf "%s line %d: %s" path (index + 1)))
    |> List.sequenceResultM
