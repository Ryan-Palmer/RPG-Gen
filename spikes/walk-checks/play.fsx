// Four saved lines that are only a walk to a place where the act's event waits, each played as one turn, some times over, by the
// build this script stands beside (Gemma, through gpu.sh): dotnet fsi spikes/walk-checks/play.fsx <runs folder> <times> <out.jsonl>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let runs, times, out = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let starts =
    [ "20261231-010105-365-turn-new-1", "painted-7", 8
      "20261231-010105-365-turn-new-1", "painted-38", 39
      "20261231-010807-365-turn-new-2", "cider-43", 44
      "20261231-010807-365-turn-new-2", "cider-9", 10 ]

for time in 1..times do
    for run, scenario, number in starts do
        let story =
            RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, run))
            |> Result.defaultWith failwith
            |> List.find (fun story -> story.Scenario = scenario)

        let turn = Saved.turns (run, story) |> List.find (fun turn -> turn.Page.Number = number)

        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = $"{scenario}-{time}"
              Title = turn.Before.Bible.Title
              Seed = Rng.scenarioSeed scenario (100 + time)
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = Some StoryDifficulty.Normal
              Follows = None }

        let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

        match (Pipeline.turn engine header turn.Earlier turn.Page.Input ignore CancellationToken.None).Result with
        | Error error -> printfn $"FAILED {scenario} {time}: {error}"
        | Ok page ->
            let ended = Evolve.fold turn.Before (Evolve.pageEvents page)
            let rolled = page.Rolls |> List.filter (fun roll -> roll.IsChecked || roll.IsContested) |> List.length
            let isOffered = page.Timings |> Map.tryFind "eventoffered" |> Option.exists (fun value -> value > 0.0)
            let isTold = page.Events |> List.exists _.IsBeatGiven
            let isThere = ended.PartyLocation = turn.After.PartyLocation
            File.AppendAllText(out, Json.serialize page + "\n")
            printfn $"{scenario} {time}: checks {rolled}; event given {isOffered}, told {isTold}; there {isThere}"
