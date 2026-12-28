// #383: events of the plan that play told (BeatGiven) and that need a person or creature: is that one in the log after the
// page? No model. Build first. dotnet fsi told.fsx <first run stamp> <least pages>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let first, least = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2]

let rows =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          if String.CompareOrdinal(Path.GetFileName run, first) >= 0 then
              match (try RPGGen.Eval.StoryJudge.readStories run with _ -> Error "unreadable") with
              | Error _ -> ()
              | Ok stories ->
                  for story in stories |> List.filter (fun story -> story.Pages.Length >= least) do
                      let turns = Saved.turns (Path.GetFileName run, story) |> List.ofSeq
                      for turn in turns do
                          for event in turn.Page.Events do
                              match event, turn.After.Arc with
                              | BeatGiven(key, _), Some arc ->
                                  for beat in arc.Beats |> List.filter (fun beat -> beat.Key = key) do
                                      for entry in beat.Needs |> List.choose (fun need -> StoryArc.tryCast need arc) do
                                          if entry.Kind = CastCreature || entry.Kind = CastPerson then
                                              let later =
                                                  turns
                                                  |> List.filter (fun other -> other.Page.Number > turn.Page.Number)
                                                  |> List.exists (fun other ->
                                                      other.After.Arc |> Option.exists (fun arc ->
                                                          StoryArc.tryCast entry.Key arc |> Option.exists _.Bound.IsSome))
                                              Path.GetFileName run, story.Scenario, story.Seed, turn.Page.Number, entry, later, beat.What
                              | _ -> () ]

for kind in [ CastCreature; CastPerson ] do
    let these = rows |> List.filter (fun (_, _, _, _, entry, _, _) -> entry.Kind = kind)
    let missing = these |> List.filter (fun (_, _, _, _, entry, _, _) -> entry.Bound.IsNone)
    printfn "%A: told %d, not in the log after the page %d, of these made on a later page %d" kind these.Length missing.Length (missing |> List.filter (fun (_, _, _, _, _, later, _) -> later) |> List.length)
    for run, scenario, seed, page, entry, later, what in missing do printfn "  %s %s s%d p%d %s (later %b): %s" run scenario seed page entry.Name later what
