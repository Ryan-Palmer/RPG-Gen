// Mark F (#542): the Interpreter step of play, whole, on six saved lines about The Smugglers, three times each: whom each act is aimed at.
//   bash /i/Repos/RPGGen/.run/gpu.sh <who> dotnet fsi spikes/self-roll-542/aim.fsx
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "../story-bugs/saved.fsx"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let lines =
    [ "20261227-164052-hunt-typed-3", "compass-typed/1", [ 21; 22; 24 ]
      "20261218-111932-arc-soak-new", "compass-chaotic/1", [ 2; 3; 4 ] ]

/// Whom an act names: its opponent, its target or what its check is against.
let aimedAt (action: PlannedAction) =
    match action.Kind with
    | Contest(_, opponent, _) -> Some(Id.character opponent)
    | Attack(target, _) -> Some(Id.character target)
    | Check(_, _, _, _, against) -> against |> Option.map (fun (ObstacleId id) -> id)
    | _ -> None

let run () =
    task {
        let! mode = ModelGuard.detect "before the run"
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults

        for folder, name, numbers in lines do
            let turns =
                match StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{folder}" with
                | Ok stories ->
                    stories
                    |> List.filter (fun story -> $"{story.Scenario}/{story.Seed}" = name)
                    |> List.collect (fun story -> Saved.turns (folder, story))
                | Error error -> failwith error

            for turn in turns |> List.filter (fun turn -> List.contains turn.Page.Number numbers) do
                for repeat in 1..3 do
                    let view = Interpret.view turn.Before turn.Earlier
                    let! result, _, _ = Interpret.interpret engine turn.Before view turn.Page.Input CancellationToken.None

                    match result with
                    | Error error -> printfn $"{name} p{turn.Page.Number} {repeat}: ERROR {error}"
                    | Ok(actions, _) ->
                        for action in actions do
                            let aim = aimedAt action |> Option.defaultValue "-"
                            let kind = $"{action.Kind}".Replace("\n", " ")
                            printfn $"{name} p{turn.Page.Number} {repeat} | {Id.character action.Actor} -> {aim} | {kind} | {action.Intent}"

        do! ModelGuard.ensure (ModelGuard.live mode) "after the run (its result is not valid)"
    }

run().Wait()
