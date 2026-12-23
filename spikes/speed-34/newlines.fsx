/// The model's tokens that hold a line break, read from the GGUF file's vocabulary (#34). Offline: loads no model.
/// dotnet fsi spikes/speed-34/newlines.fsx <model.gguf>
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

if reader.ReadUInt32() <> 0x46554747u then failwith "not a GGUF file"
reader.ReadUInt32() |> ignore
reader.ReadUInt64() |> ignore

for _ in 1UL .. reader.ReadUInt64() do
    let key = text ()
    let kind = reader.ReadUInt32()

    if key = "tokenizer.ggml.tokens" then
        reader.ReadUInt32() |> ignore
        let tokens = [| for _ in 1UL .. reader.ReadUInt64() -> text () |]
        printfn "%d tokens" tokens.Length

        for id, token in tokens |> Array.indexed |> Array.filter (fun (_, token) -> token.Contains '\n' || token = "<0x0A>") do
            printfn "%d %s" id (token.Replace("\n", "\\n"))
    else
        skip kind
