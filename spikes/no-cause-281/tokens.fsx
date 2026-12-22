/// #281, no GPU: which answer words are one token for a model, from the vocabulary in its GGUF file.
///   dotnet fsi spikes/no-cause-281/tokens.fsx <file.gguf> WORD [WORD...]
open System.IO
open System.Text

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let reader = new BinaryReader(File.OpenRead args.Head)
let text () = reader.ReadBytes(int (reader.ReadUInt64())) |> Encoding.UTF8.GetString

/// Bytes of each fixed-size GGUF value type.
let size =
    function
    | 0u | 1u | 7u -> 1L
    | 2u | 3u -> 2L
    | 4u | 5u | 6u -> 4L
    | 10u | 11u | 12u -> 8L
    | other -> failwith $"type {other}"

let skip (bytes: int64) = reader.BaseStream.Seek(bytes, SeekOrigin.Current) |> ignore

let rec passValue kind =
    match kind with
    | 8u -> text () |> ignore
    | 9u ->
        let inner = reader.ReadUInt32()
        let length = int64 (reader.ReadUInt64())
        if inner = 8u then (for _ in 1L .. length do text () |> ignore) else skip (length * size inner)
    | fixedSize -> skip (size fixedSize)

/// The tokens array, passing the values before it.
let rec tokens left =
    if left = 0UL then
        failwith "no tokenizer.ggml.tokens"
    else
        let key = text ()
        let kind = reader.ReadUInt32()

        if key = "tokenizer.ggml.tokens" then
            reader.ReadUInt32() |> ignore
            Array.init (int (reader.ReadUInt64())) (fun _ -> text ()) |> Set.ofArray
        else
            passValue kind
            tokens (left - 1UL)

reader.ReadUInt32() |> ignore
printfn "GGUF version %d" (reader.ReadUInt32())
reader.ReadUInt64() |> ignore
let vocabulary = tokens (reader.ReadUInt64())
printfn "%d tokens" vocabulary.Count

for word in args.Tail do
    printfn "%-10s one token: %b" word (vocabulary.Contains word)
