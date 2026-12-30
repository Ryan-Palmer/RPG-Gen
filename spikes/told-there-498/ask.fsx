// #498, section 6: the question alone, as play asks it. NEEDS THE GPU: only through .run/gpu.sh.
// dotnet fsi spikes/told-there-498/ask.fsx <set.json> <out.jsonl>
#load "../refs.fsx"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Case =
    { Id: string; Run: string; Scenario: string; Page: int; Place: string; About: string; Input: string
      Event: bool; Road: bool; First: bool; Lines: ToldPlace.Telling list; Told: string }

let file, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let cases: Case list = File.ReadAllText file |> Json.deserialize |> Result.defaultWith failwith
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)) Llm.defaults
let clock = Diagnostics.Stopwatch.StartNew()
File.WriteAllText(out, "")

for case in cases do
    let place =
        { Id = LocationId "x"; Name = case.Place; Description = case.About; Visual = ""; Exits = []; Tags = Set.empty }: Location

    // Both orders always, so that the bar can be set afterwards.
    let answers =
        [ for order in ToldPlace.orders case.Lines do
              let question = ArrivalPrompts.toldQuestion place case.Lines order
              let odds, _ = ((ToldPlaceStep.asker engine) ArrivalPrompts.toldRule question (Creatures.letters order.Length) CancellationToken.None).Result
              order, odds ]

    let none =
        [ for order, odds in answers do
              let letters = Creatures.letters order.Length
              match Odds.sharesInEveryOrder letters [ odds ] with
              | Some [ share ] -> share letters[List.findIndex Option.isNone order]
              | _ -> 1.0 ]

    let best =
        Creatures.shares answers
        |> Option.map (List.filter (fst >> Option.isSome) >> List.sortByDescending snd >> List.head >> fst >> Option.get >> (+) 1)

    File.AppendAllText(out, $"{case.Id}\t{defaultArg best 0}\t{List.max none:F5}\n")

printfn "%d cases in %.0f s" cases.Length clock.Elapsed.TotalSeconds
