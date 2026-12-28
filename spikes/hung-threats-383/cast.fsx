// #383: the plan's creatures over saved long stories: is each ever made in the log, when, and what became of the events that
// need it? No model. Build first. dotnet fsi cast.fsx <first run stamp> <least pages>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let first, least = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2]

let rows =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.sort
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, first) >= 0)
    |> Array.toList
    |> List.collect (fun run ->
        match (try RPGGen.Eval.StoryJudge.readStories run with _ -> Error "unreadable") with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName run, story)
        | Error _ -> [])
    |> List.filter (fun (_, story) -> story.Pages.Length >= least)
    |> List.choose (fun (run, story) ->
        let turns = Saved.turns (run, story)
        turns
        |> List.tryLast
        |> Option.bind (fun last ->
            last.After.Arc
            |> Option.map (fun arc ->
                [ for entry in arc.Cast do
                      if entry.Kind = CastCreature then
                          let given =
                              turns
                              |> List.tryPick (fun turn ->
                                  turn.Page.Events
                                  |> List.tryPick (function
                                      | BeatGiven(key, page) when
                                          arc.Beats |> List.exists (fun beat -> beat.Key = key && List.contains entry.Key beat.Needs)
                                          -> Some page
                                      | _ -> None))
                          let hasEvent = arc.Beats |> List.exists (fun beat -> List.contains entry.Key beat.Needs)
                          run, story.Scenario, story.Seed, entry.Name, entry.Role, entry.Bound |> Option.map snd, hasEvent, given ],
                turns.Length)))

let creatures = rows |> List.collect fst
let count test = creatures |> List.filter test |> List.length
printfn "stories with an arc %d, with a creature in the cast %d" rows.Length (rows |> List.filter (fun (found, _) -> not found.IsEmpty) |> List.length)
printfn "creatures %d | ever made %d | with an event %d, of these made %d | event told by code %d, of these made %d"
    creatures.Length
    (count (fun (_, _, _, _, _, made, _, _) -> made.IsSome))
    (count (fun (_, _, _, _, _, _, has, _) -> has))
    (count (fun (_, _, _, _, _, made, has, _) -> has && made.IsSome))
    (count (fun (_, _, _, _, _, _, _, given) -> given.IsSome))
    (count (fun (_, _, _, _, _, made, _, given) -> given.IsSome && made.IsSome))
printfn "made on page: %A" (creatures |> List.choose (fun (_, _, _, _, _, made, _, _) -> made) |> List.sort)
for run, scenario, seed, name, role, made, has, given in creatures do
    if run.Contains "play-28" then printfn "%s s%d | %s: %s | made %A event %b told %A" scenario seed name role made has given
