// #578, no model: the first answer and the kept repair of each played page with a refused blow, put through the real
// `Resolve.attempt` and `Resolve.better` again. Says whether the repair is chosen, as it was live.
//   dotnet fsi choose.fsx <played.jsonl>...   (files that play.fsx wrote)
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Played =
    { Run: string
      Story: string
      Asked: string
      Page: Page }

let played =
    [ for file in List.ofArray fsi.CommandLineArgs |> List.skip 1 do
          for line in File.ReadLines file do
              let one = System.Text.Json.JsonSerializer.Deserialize<Played>(line, Json.options)
              let first = one.Page.FirstRejected |> Option.defaultValue []
              if first |> List.exists (fun no -> no.Errors |> List.exists _.Contains("lands on nobody")) then one ]

let runs =
    played
    |> List.map _.Run
    |> List.distinct
    |> List.map (fun run ->
        match StoryJudge.readStories (Path.Combine("I:/Repos/RPGGen/evals/runs", run)) with
        | Ok found -> run, found
        | Error why -> failwith $"{run}: {why}")
    |> Map.ofList

let attempt (page: Page) (before: World) ops =
    let mechanics: Mechanics.Outcome =
        { World = before; Rolls = []; Events = []; Attacked = Set.empty; Rested = false; Played = [] }

    let raw: Resolution =
        { Ops = ops
          Reply = None
          Time = Moments 1
          Beat = page.Beat
          Illustration = { Shot = ""; Mood = "" }
          Summary = page.Summary }

    Resolve.attempt (Decide.unchecked (Rng.seeded 1UL)) before mechanics [] [] page.Input raw

let chosen =
    [ for one in played do
          let before =
              runs[one.Run]
              |> List.filter (fun story -> $"{story.Scenario}/{story.Seed}" = one.Story)
              |> List.collect (fun story -> Saved.turns (one.Run, story))
              |> List.find (fun turn -> turn.Page.Number = one.Page.Number)
              |> _.Before

          let first = attempt one.Page before (one.Page.FirstOps |> Option.defaultValue [])
          let repair = attempt one.Page before one.Page.Requested
          let isRepair = obj.ReferenceEquals(Resolve.better first repair, repair)
          if not isRepair then
              printfn $"FIRST {one.Story} p{one.Page.Number}: {first.BlowRefused} {repair.BlowRefused}"
          isRepair ]

printfn $"{chosen.Length} refused pages, the repair chosen on {chosen |> List.filter id |> List.length}"
