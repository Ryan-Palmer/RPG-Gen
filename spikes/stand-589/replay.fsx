/// #589: the Resolver asked again for the pages of items.tsv, from each page's own words, actions and dice, by the build
/// whose DLLs stand beside it (copy the script into the head build's tree for the head arm). Through the GPU queue.
/// dotnet fsi spikes/stand-589/replay.fsx <arm> <out.jsonl> <items.tsv>
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private arm, private out, private itemsFile =
    fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let private stories =
    File.ReadAllLines itemsFile
    |> Seq.map _.Split('|').[0]
    |> Seq.distinct
    |> Seq.collect (fun run ->
        StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}"
        |> Result.defaultValue []
        |> List.map (fun story -> $"{run}|{story.Scenario}:{story.Seed}", Array.ofList story.Pages))
    |> Map.ofSeq

let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.)
let private engine = Shared.create http Llm.defaults

let private d20s (page: Page) =
    page.Rolls
    |> List.collect (function
        | Checked(_, _, _, roll, _) -> roll.Faces
        | Contested(_, roll, _, opposing, _) -> roll.Faces @ opposing.Faces
        | Attacked(_, _, _, roll, _, _, _, _) -> roll.Faces
        | _ -> [])

for repeat in 1..2 do
    for item in File.ReadAllLines itemsFile do
        let parts = item.Split ':'
        let pages = stories[$"{parts[0]}:{parts[1]}"] // the first part is "<run>|<scenario>"
        let number = int parts[2]
        let history = List.ofArray pages[0 .. number - 1]
        let before = Evolve.ofPages history
        let page = pages[number]
        let dice = d20s page
        let dice = if dice.IsEmpty then [ 1 ] else dice

        try
            let mechanics = Mechanics.run (Rng.fixedRolls dice) before page.Actions

            let resolved =
                Resolve.resolveStep
                    engine
                    before
                    mechanics
                    history
                    page.Input
                    page.Actions
                    (Rng.seeded (uint64 (number + repeat)))
                    ignore
                    CancellationToken.None
                |> fun task -> task.Result

            match resolved with
            | Error error -> eprintfn $"{item}: {error}"
            | Ok resolved ->
                let at (world: World) = World.placeName world world.PartyLocation

                let line =
                    {| Item = item
                       Arm = arm
                       Repeat = repeat
                       From = at before
                       To = at resolved.World
                       Known = [ for place in before.Locations.Values -> place.Name ]
                       Input = page.Input
                       Beat = resolved.Resolution.Beat
                       Answer = Json.serialize resolved.Resolution
                       Call = Json.serialize resolved.ResolveCall |}

                File.AppendAllText(out, JsonSerializer.Serialize line + "\n")
                printfn $"{arm} {repeat} {item} {line.From} -> {line.To}"
        with error ->
            eprintfn $"{item}: {error.Message}"
