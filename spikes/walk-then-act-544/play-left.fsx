// #544: twelve turns with somebody left behind, each once from a saved story. NEEDS THE GPU: only through .run/gpu.sh.
//   dotnet fsi spikes/walk-then-act-544/play-left.fsx <out.jsonl> [check]     `check`: the cases as they stand, no model
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]
let isCheck = fsi.CommandLineArgs |> Array.contains "check"

// The hunt's page six times; three pages whose old text tells that the foe had gone; three whose story still has the person there.
let cases =
    [ for time in 1..6 -> "20261227-164052-hunt-typed-3", "compass-typed", 1, 8, time, "corvin-slate"
      yield "20261221-235419-105-combat-b", "greyhollow-goblins", 1, 7, 1, "goblin-archer"
      yield "20261224-101204-297-combat-clear-2", "bell-bandits", 2, 7, 1, "crossbow-bandit"
      yield "20261224-101204-297-combat-clear-2", "compass-wolves", 1, 7, 1, "scarred-wolf"
      yield "20261224-210007-317-dangers-head", "foe-07", 1, 30, 1, "shadow-pursuer"
      yield "20261225-000235-393-play-long-new", "compass-long", 1, 16, 1, "thal"
      yield "20261225-204249-435-last-compass-3", "compass-long", 4, 4, 1, "the-ferryman" ]

let engine = lazy (Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults)

for run, scenario, seed, number, time, who in cases do
    let story =
        StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}"
        |> Result.defaultWith failwith
        |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)

    let old = story.Pages |> List.find (fun page -> page.Number = number)
    let pages = story.Pages |> List.filter (fun page -> page.Number < number)
    let world = Evolve.ofPages pages
    let person = world.Characters[CharacterId who]

    if isCheck then
        printfn $"{scenario}/{seed} p{number}: {person.Name} at {world.Locations[person.Location].Name}, met there {PlayersView.lastMet pages |> Map.tryFind person.Id = Some person.Location}; party at {world.Locations[world.PartyLocation].Name}, fight {world.Combat.IsSome}, page {pages.Length} | {old.Input}"
    else
        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = $"{run}/{scenario}/{seed}/{time}"
              Title = world.Bible.Title
              Seed = Rng.scenarioSeed $"{run}/{scenario}/{seed}/544" time
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = Some StoryDifficulty.Normal
              Follows = None }

        let clock = Diagnostics.Stopwatch.StartNew()
        let page = (Pipeline.turn engine.Value header pages old.Input ignore CancellationToken.None).Result
        let after = page |> Result.map (fun page -> Evolve.ofPages (pages @ [ page ]))
        let stays = after |> Result.map (fun after -> after.PartyLocation = world.PartyLocation) |> Result.defaultValue false
        let reasons = page |> Result.map (fun page -> page.Rolls |> List.choose (function Refused(_, reason) -> Some reason | _ -> None)) |> Result.defaultValue []
        let error = match page with Error error -> error | Ok _ -> ""
        File.AppendAllText(out, Json.serialize {| Case = $"{scenario}/{seed} p{number}"; Time = time; Who = person.Name; Input = old.Input; Stays = stays; Reasons = reasons; Error = error; Page = Result.toOption page; Old = old; Before = List.last pages |} + "\n")
        printfn $"{scenario}/{seed} p{number} ({time}): stays {stays}; %A{reasons} {error} {clock.Elapsed.TotalSeconds:F1} s"
