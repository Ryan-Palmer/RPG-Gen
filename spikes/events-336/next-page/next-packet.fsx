open System
open System.IO
open System.Text
open System.Text.Json
let rows =
    JsonDocument.Parse(File.ReadAllText ".run/next.json").RootElement.EnumerateArray()
    |> Seq.sortBy (fun r -> r.GetProperty("id").GetString())
    |> List.ofSeq
let text = StringBuilder()
for index, r in List.indexed rows do
    let s (n: string) = r.GetProperty(n).GetString()
    text.AppendLine(sprintf "## Case %d\nPLACE: %s\nPAGE A:\n%s\nTHE PLAYER THEN WRITES: %s\nPAGE B:\n%s\n" index (s "place") (s "first") (s "nextInput") (s "second")) |> ignore
File.WriteAllText(".run/next-packet.md", string text)
printfn "%d cases, %d chars" rows.Length text.Length
