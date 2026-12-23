/// #281 redesign, offline: every saved turn page of the eval runs with the world before it, and each condition its ops gave.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = RunsRoot.folder Context.repoRoot

type Turn =
    { Run: string
      Scenario: string
      Seed: int
      Page: Page
      Before: World
      Accepted: Op list }

let load (wanted: string -> bool) =
    Directory.GetDirectories runs
    |> Array.filter (fun folder ->
        wanted (Path.GetFileName folder) && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.toList
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.collect (fun ((scenario, seed), lines) ->
            (Evolve.empty, lines |> List.map _.Page |> List.sortBy _.Number)
            ||> List.mapFold (fun world page ->
                let rejected = page.Rejected |> List.map _.Op

                { Run = Path.GetFileName folder
                  Scenario = scenario
                  Seed = seed
                  Page = page
                  Before = world
                  Accepted = page.Requested |> List.filter (fun op -> not (List.contains op rejected)) },
                Evolve.fold world (Evolve.pageEvents page))
            |> fst
            |> List.filter (fun turn -> turn.Page.Number > 0))
        |> List.toArray)
    |> Array.toList

/// Each condition an accepted op gave that the character did not have, with who.
let given (turn: Turn) =
    turn.Accepted
    |> List.choose (function
        | AddCondition(who, condition, minutes) when
            turn.Before.Characters.TryFind who |> Option.forall (fun character -> not (character.Conditions.ContainsKey condition)) ->
            Some(who, condition, minutes)
        | _ -> None)
    |> List.distinct

let isHero (turn: Turn) who = List.contains who turn.Before.Party
