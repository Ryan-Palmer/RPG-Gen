// #486 offline (no model): how many lines of the Resolver's note the guard keeps back in saved stories, with the first act's
// turning point given a place of its cast, while no page has named that place. By kind, and by a whole-name or a one-word match.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/lead-486/guard.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261222" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories -> [| for _, _, story in stories -> List.ofSeq story |]
            | Error _ -> [||]
        with _ ->
            [||])
    |> Array.filter (fun story -> story.Length > 2 && story.Head.Number = 0)
    |> Array.distinctBy (fun story -> story |> List.truncate 3 |> List.map _.Narration)

let kind (line: string) =
    [ "SCENE QUESTION"; "This scene has run"; "THE LAST SCENE"; "MEANWHILE"; "COMPLICATION"; "IF THE ACTION ALLOWS"; "THE STORY'S NEXT TURN" ]
    |> List.tryFind line.StartsWith
    |> Option.defaultValue "clue, truth, want or job"

let lines =
    stories
    |> Array.Parallel.collect (fun story ->
        [| for count in 1 .. min 8 (story.Length - 1) do
               let pages = List.truncate count story
               let world = Evolve.ofPages pages

               match world.Arc with
               | Some arc when StoryArc.current arc |> Option.exists (fun act -> act.Number = 1) ->
                   match arc.Cast |> List.tryFind (fun entry -> entry.Kind = CastPlace && entry.Key <> arc.Opening.Place) with
                   | Some goal when not (PlayersView.told pages goal.Name) ->
                       for line in (NotebookPrompts.notebookNote world pages false false).Split '\n' do
                           if line.Trim() <> "" then
                               kind line, PlayersView.namesWhole goal.Name line, PlayersView.named goal.Name line
                   | _ -> ()
               | _ -> () |])

for name, group in lines |> Array.groupBy (fun (name, _, _) -> name) do
    let whole = group |> Array.filter (fun (_, whole, _) -> whole) |> Array.length
    let one = group |> Array.filter (fun (_, _, one) -> one) |> Array.length
    printfn "%-28s %6d lines, whole name %4d, one word %4d" name group.Length whole one
