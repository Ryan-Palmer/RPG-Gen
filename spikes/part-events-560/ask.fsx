// #560: the question of docs/design/place-in-place.md section 16, as play asks it, over saved cards. NEEDS THE GPU: only through .run/gpu.sh.
//   dotnet fsi spikes/part-events-560/ask.fsx <cards.jsonl> <out.tsv>
#load "../refs.fsx"
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

type Card = { id: int; isNamesake: bool; part: Location; whole: Location; beat: string }

let cards = File.ReadAllLines fsi.CommandLineArgs[1] |> Array.map (Json.deserialize<Card> >> Result.defaultWith failwith) |> List.ofArray
let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let mode = (ModelGuard.detect "the part question").Result
let words = [ "YES"; "NO" ]
let clock = System.Diagnostics.Stopwatch.StartNew()

for card in cards |> List.filter (_.isNamesake >> not) do
    let question = ArrivalPrompts.withinQuestion card.whole card.part card.beat
    let odds = (askClosed engine "withincheck" ArrivalPrompts.withinRule words everyOrder question [ words; List.rev words ] CancellationToken.None).Result |> List.map fst
    let yes = Odds.sharesInEveryOrder words odds |> Option.map (List.map (fun share -> share "YES")) |> Option.defaultValue []
    let shown = yes |> List.map (sprintf "%.3f") |> String.concat "\t"
    File.AppendAllText(fsi.CommandLineArgs[2], $"{card.id}\t{shown}\n")

printfn "done %A in %.0f s" mode clock.Elapsed.TotalSeconds
