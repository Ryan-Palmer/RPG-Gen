/// Eval JSON lines files: one value per line, appended as a run goes and read back by the later steps.
module RPGGen.Eval.Jsonl

open System.IO
open System.Threading
open FsToolkit.ErrorHandling
open RPGGen.Engine

/// Writes the text at the file's end. While another program holds the file (a scanner, a reader), it waits 0.2 s and tries
/// again, `left` times more; then the error stands.
[<TailCall>]
let rec private appendText (left: int) (path: string) (text: string) =
    let written =
        try
            File.AppendAllText(path, text)
            true
        with :? IOException when left > 0 ->
            false

    if not written then
        Thread.Sleep 200
        appendText (left - 1) path text

/// Adds one value as a line.
let append (path: string) (value: 'T) = appendText 25 path (Json.serialize value + "\n")

/// Every non-blank line of the file read as a `'T`; the first line that does not parse is the error, with its
/// number. The file must exist.
let read<'T> (path: string) =
    File.ReadAllLines path
    |> Array.toList
    |> List.filter (fun line -> line.Trim() <> "")
    |> List.mapi (fun index line ->
        Json.deserialize<'T> line |> Result.mapError (sprintf "%s line %d: %s" path (index + 1)))
    |> List.sequenceResultM
