// docs/design/event-at-place.md, the probe: the arrival call on each card of set.json, through the Narrator's agent.
// LM Studio with Gemma. From the repository root, after dotnet build RPGGen.slnx: dotnet fsi spikes/event-469/run.fsx
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"
let private here = __SOURCE_DIRECTORY__
let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let private engine = Shared.create http Llm.defaults
let private out = Path.Combine(here, "out.jsonl")
File.WriteAllText(out, "")

for card in (JsonDocument.Parse(File.ReadAllText(Path.Combine(here, "set.json")))).RootElement.EnumerateArray() do
    let text (name: string) = card.GetProperty(name).GetString()
    let number = card.GetProperty("Page").GetInt32()

    let pages =
        match Images.readSet (Path.Combine(runs, text "Run", "pages.jsonl")) with
        | Error error -> failwith error
        | Ok found ->
            found
            |> List.ofSeq
            |> List.pick (fun (scenario, seed, pages) ->
                if scenario = text "Scenario" && string seed = text "Seed" then
                    Some(List.ofSeq pages)
                else
                    None)
            |> List.filter (fun page -> page.Number <= number)

    let page = List.last pages
    let seen = PlayersView.seen pages "" (Evolve.ofPages pages)

    let prompt =
        ArcPrompts.arrivalUser
            (Slice.narratorsState false seen pages)
            page.Narration
            (text "Place")
            (text "What")
            (Option.ofObj (text "Next"))

    let watch = Stopwatch.StartNew()

    let told =
        Llm.stream engine.Narrator prompt CancellationToken.None
        |> TaskSeq.fold
            (fun (parts: string) item ->
                match item with
                | Llm.Delta(delta, _) -> parts + delta
                | _ -> parts)
            ""
        |> fun task -> task.Result

    let row =
        {| Card = card.GetProperty("Card").GetInt32()
           Told = told.Trim()
           Seconds = watch.Elapsed.TotalSeconds |}

    File.AppendAllText(out, JsonSerializer.Serialize row + "\n")
    printfn "%d %.1fs %d characters" row.Card row.Seconds row.Told.Length
