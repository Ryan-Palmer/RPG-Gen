/// #32: eval stories that play on after every party member is dead, and pages where a dead member still rolls or acts.
///   dotnet fsi spikes/soak-32/deadparty.fsx [name part ...]
#r "../../.run/eval-soak-32/RPGGen.Core.dll"
#r "../../.run/eval-soak-32/RPGGen.Engine.dll"
#r "../../.run/eval-soak-32/RPGGen.Eval.dll"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let parts = fsi.CommandLineArgs |> Array.skip 1
let dead (world: World) id = World.tryCharacter id world |> Option.exists (fun member' -> member'.Life = Dead)

let stories =
    Directory.GetDirectories @"I:\Repos\RPGGen\evals\runs"
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")) && (parts.Length = 0 || parts |> Array.exists (Path.GetFileName(folder).Contains)))
    |> Array.Parallel.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.groupBy (fun line -> line.Scenario, line.Seed)
        |> Array.map (fun ((scenario, seed), lines) ->
            let pages = lines |> Array.map _.Page |> Array.sortBy _.Number |> Array.toList

            let steps =
                ((Evolve.empty, []), pages)
                ||> List.fold (fun (world, steps) page ->
                    let after = Evolve.fold world (Evolve.pageEvents page)
                    after, (page, world, after) :: steps)
                |> snd
                |> List.rev

            // Turn pages written when the whole party was already dead.
            let after = steps |> List.filter (fun (_, before, _) -> not before.Party.IsEmpty && before.Party |> List.forall (dead before)) |> List.map (fun (page, _, _) -> page)
            // Turn pages where someone in the party was dead already but still rolled a check.
            let ghosts =
                steps
                |> List.filter (fun (page, before, _) ->
                    page.Rolls |> List.exists (function Checked(actor, _, _, _, _) -> before.Party |> List.contains actor && dead before actor | _ -> false))
                |> List.length
            Path.GetFileName folder, $"{scenario}-s{seed}", pages.Length, after, ghosts))
    |> Array.toList

let played = stories |> List.filter (fun (_, _, _, after, _) -> not after.IsEmpty)
let pages = stories |> List.sumBy (fun (_, _, pages, _, _) -> pages)
printfn "%d stories, %d pages; stories played on after the whole party died: %d, pages written then: %d; pages where a dead hero rolled: %d" stories.Length pages played.Length (played |> List.sumBy (fun (_, _, _, after, _) -> after.Length)) (stories |> List.sumBy (fun (_, _, _, _, ghosts) -> ghosts))
for run, story, pages, after, _ in played |> List.sortByDescending (fun (run, _, _, _, _) -> run) |> List.truncate 25 do
    printfn "  %s/%s: dead before page %d of %d" run story after.Head.Number (pages - 1)
