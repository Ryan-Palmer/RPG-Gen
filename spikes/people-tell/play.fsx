// One real turn for each line, with the build beside this script.   (Gemma, through gpu.sh)
//   dotnet fsi <folder>/play.fsx <arm> <runs folder> <rows.jsonl> <out.jsonl>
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

type Row = { Id: string; Run: string; Story: string; Page: int; Input: string }

let arm, runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[4]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let behind: PlotStep.Plotter =
    { PlotStep.plotter engine with
        Plan = fun _ _ _ -> Task.FromResult(Error "not asked")
        Scene = fun _ _ -> Task.FromResult(Error "not asked")
        Arc = None
        Looks = None
        Shops = None
        Ways = None }

let ct = CancellationToken.None
let clock = Diagnostics.Stopwatch.StartNew()

let finished =
    if File.Exists out then
        File.ReadLines out |> Seq.map (fun line -> (Text.Json.JsonDocument.Parse line).RootElement.GetProperty("Id").GetString()) |> Set.ofSeq
    else
        Set.empty

for line in File.ReadAllLines fsi.CommandLineArgs[3] do
    let row = Json.deserialize<Row> line |> Result.defaultWith failwith

    // A piece of the card's time is ten minutes at most: the next call goes on where this one stopped.
    if not (finished.Contains row.Id) && clock.Elapsed.TotalMinutes < 9.0 then
        let before =
            File.ReadLines(Path.Combine(runs, row.Run, "pages.jsonl"))
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
            |> Seq.filter (fun saved -> $"{saved.Scenario}-s{saved.Seed}" = row.Story && saved.Page.Number < row.Page)
            |> Seq.map _.Page
            |> Seq.sortBy _.Number
            |> Seq.toList

        let header: StoryHeader =
            { LogVersion = 1
              Id = row.Id
              Title = "The Story"
              Seed = 380UL + uint64 row.Page
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        let turned =
            try
                (Pipeline.turn engine header before row.Input ignore ct).Result
            with error ->
                Error(string error)

        let save (page: Page option) told events failed =
            File.AppendAllText(
                out,
                Json.serialize
                    {| Id = row.Id
                       Arm = arm
                       Input = row.Input
                       Marks = page |> Option.map (_.Timings >> Map.toList >> List.filter (snd >> (<) 0.0) >> List.map fst) |> Option.defaultValue []
                       Told = told
                       Behind = events
                       Failed = failed
                       Broken = page |> Option.map (Invariants.checkPage (Evolve.ofPages before)) |> Option.defaultValue []
                       Page = page |}
                + "\n"
            )

        match turned with
        | Error error -> save None "" [] (string error)
        | Ok page ->
            let after = (PlotStep.plotStep behind (before @ [ page ]) ct).Result
            save (Some page) (Json.serialize after.Notebook) after.Arc ""

        printfn $"{row.Id}: {clock.Elapsed.TotalMinutes:F1} minutes"
