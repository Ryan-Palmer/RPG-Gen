// #551: is the app's rule (StoryArc.placeByWords) the one the readers judged? Over .run/551/words.jsonl (words.fsx). No model.
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
type Row = { What: string; Places: string list; Words: string }
let rows = File.ReadAllLines ".run/551/words.jsonl" |> Array.toList |> List.map JsonSerializer.Deserialize<Row>
let other = rows |> List.filter (fun row -> StoryArc.placeByWords row.Places row.What <> Option.ofObj row.Words)
printfn "%d events, %d with a place, %d differ" rows.Length (rows |> List.filter (fun row -> not (isNull row.Words)) |> List.length) other.Length
for row in List.truncate 10 other do printfn "%A | %s | %s" (StoryArc.placeByWords row.Places row.What) row.Words row.What
