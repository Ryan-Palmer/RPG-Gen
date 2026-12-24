/// The pieces a word is written in, read from the vocabulary and merges in the model's own GGUF file (#417), as rows for the
/// table in src/RPGGen.Engine/AnswerWords.fs. Offline: loads no model.
/// dotnet fsi spikes/answer-tokens-417/tokens.fsx <model.gguf> WORD WORD ...
open System.IO
open System.Text

let reader = new BinaryReader(File.OpenRead fsi.CommandLineArgs[1])
let text () = Encoding.UTF8.GetString(reader.ReadBytes(int (reader.ReadUInt64())))
let sizes = Map [ 0u, 1; 1u, 1; 2u, 2; 3u, 2; 4u, 4; 5u, 4; 6u, 4; 7u, 1; 10u, 8; 11u, 8; 12u, 8 ]

let rec skip kind =
    match kind with
    | 8u -> text () |> ignore
    | 9u ->
        let inner = reader.ReadUInt32()
        let count = reader.ReadUInt64()
        for _ in 1UL .. count do skip inner
    | _ -> reader.ReadBytes sizes[kind] |> ignore

let strings () =
    reader.ReadUInt32() |> ignore
    [| for _ in 1UL .. reader.ReadUInt64() -> text () |]

if reader.ReadUInt32() <> 0x46554747u then failwith "not a GGUF file"
reader.ReadUInt32() |> ignore
reader.ReadUInt64() |> ignore

let read =
    [ for _ in 1UL .. reader.ReadUInt64() do
          let key = text ()
          let kind = reader.ReadUInt32()

          match key with
          | "tokenizer.ggml.tokens"
          | "tokenizer.ggml.merges" -> key, strings ()
          | "tokenizer.ggml.model" -> key, [| text () |]
          | _ -> skip kind ]
    |> Map.ofList

let modelKey = "tokenizer.ggml.model"
let vocabulary = Set.ofArray read["tokenizer.ggml.tokens"]
let ranks = read["tokenizer.ggml.merges"] |> Array.mapi (fun rank pair -> pair, rank) |> dict

/// Byte pair merging: the pair with the lowest rank is joined first, until none is left.
let rec pieces (parts: string list) =
    match
        List.pairwise parts
        |> List.indexed
        |> List.choose (fun (index, (left, right)) ->
            match ranks.TryGetValue $"{left} {right}" with
            | true, rank -> Some(rank, index)
            | _ -> None)
    with
    | [] -> parts
    | found ->
        let _, at = List.min found
        pieces (List.take at parts @ [ parts[at] + parts[at + 1] ] @ List.skip (at + 2) parts)

let split (word: string) = word |> Seq.map string |> Seq.toList |> pieces

printfn $"{Array.head (read.Item modelKey)}, {vocabulary.Count} tokens, {ranks.Count} merges"

/// One row of the table in src/RPGGen.Engine/AnswerWords.fs for each word: the first piece as the question writes it.
for word in fsi.CommandLineArgs |> Array.skip 2 do
    let whole = split word
    printfn "          \"%s\", \"%s\" // %s" word (List.head whole) (String.concat " + " whole)
