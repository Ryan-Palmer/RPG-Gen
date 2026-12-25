// Step B (#507): each place's two lines, one real turn each, with the build beside this script.
//   dotnet fsi <folder>/play.fsx <head|new> <places.jsonl> <out.jsonl>     (Gemma, through gpu.sh)
// Copy this file into a folder that holds the arm's build in `bin` and a `refs.fsx` that points to it.
// Behind the page only the plot step's questions run, in both arms: it writes no plan, looks, arc, shops or ways.
#load "refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Place = { Id: string; Truth: string; Person: string; Ask: string; Other: string; Pages: Page list }

let arm, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[3]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let behind: PlotStep.Plotter =
    { PlotStep.plotter engine with
        Plan = fun _ _ _ -> Task.FromResult(Error "not asked")
        Scene = fun _ _ -> Task.FromResult(Error "not asked")
        Arc = None
        Looks = None
        Shops = None
        Ways = None }

/// The truths asked about before the rolls, each with its odds in every order asked (the spans hold them; none in head).
let asked = System.Collections.Concurrent.ConcurrentQueue<string * string>()

let listener =
    new Diagnostics.ActivityListener(
        ShouldListenTo = (fun _ -> true),
        Sample = Diagnostics.SampleActivity<Diagnostics.ActivityContext>(fun _ -> Diagnostics.ActivitySamplingResult.AllData),
        ActivityStopped =
            (fun span ->
                if span.OperationName = "askedforcheck" then
                    asked.Enqueue(string (span.GetTagItem "rpggen.question"), string (span.GetTagItem "rpggen.odds")))
    )

Diagnostics.ActivitySource.AddActivityListener listener

let ct = CancellationToken.None
let clock = Diagnostics.Stopwatch.StartNew()

for line in File.ReadAllLines fsi.CommandLineArgs[2] do
    let place = Json.deserialize<Place> line |> Result.defaultWith failwith

    let header: StoryHeader =
        { LogVersion = 1
          Id = place.Id
          Title = "The Story"
          Seed = 507UL + uint64 place.Pages.Length
          Created = DateTimeOffset.UnixEpoch
          Parent = None
          Style = None
          Difficulty = None
          Follows = None }

    for kind, input in [ "ask", place.Ask; "other", place.Other ] |> List.filter (snd >> (<>) "") do
        asked.Clear()

        let turned =
            try
                (Pipeline.turn engine header place.Pages input ignore ct).Result
            with error ->
                Error(string error)

        let save (page: Page option) told events failed =
            File.AppendAllText(
                out,
                Json.serialize
                    {| Id = place.Id
                       Arm = arm
                       Kind = kind
                       Truth = place.Truth
                       Person = place.Person
                       Input = input
                       Asked = [ for question, odds in asked -> {| Question = question; Odds = odds |} ]
                       Told = told
                       Behind = events
                       Failed = failed
                       Broken = page |> Option.map (Invariants.checkPage (Evolve.ofPages place.Pages)) |> Option.defaultValue []
                       Page = page |}
                + "\n"
            )

        match turned with
        | Error error -> save None "" [] (string error)
        | Ok page ->
            let after = (PlotStep.plotStep behind (place.Pages @ [ page ]) ct).Result
            save (Some page) (Json.serialize after.Notebook) after.Arc ""

    printfn $"{place.Id}: {clock.Elapsed.TotalMinutes:F1} minutes"
