// #400, mark 5: the losses on the pair's own pages, for a reader, with what play's check (`Losses.untold`) says of each; and the
// pages behind marks 7 and 8 (no model). Usage:
//   dotnet fsi spikes/round-pages-400/fresh.fsx <head run> <new run> <out folder>
// The output holds stories' text, so it stays out of the repo.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let get result = match result with Ok value -> value | Error error -> failwithf "%A" error
let out = args[2]
Directory.CreateDirectory out |> ignore

let played (pages: Page list) =
    pages
    |> List.fold (fun (world: World, told) (page: Page) ->
        let after = Evolve.fold world (Evolve.pageEvents page)
        after, (if page.Round.IsSome then (world, page, after) :: told else told)) (Evolve.empty, [])
    |> snd
    |> List.fold (fun (kept, over) (world, page, after) ->
        if over then kept, over else (world, page, after) :: kept, page.Round = Some 1) ([], false)
    |> fst

let rounds =
    [ "head", args[0]; "new", args[1] ]
    |> List.collect (fun (arm, run) ->
        get (Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")))
        |> List.collect (fun (scenario, _, pages) -> played pages |> List.map (fun (before, page, after) -> arm, scenario, before, page, after)))

let fightOf (before: World) (page: Page) =
    before.Combat |> Option.orElse (Evolve.pageEvents page |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))

let losses =
    rounds
    |> List.collect (fun (arm, scenario, before, page, after) ->
        match fightOf before page with
        | None -> []
        | Some fight ->
            let own = Losses.ofRound before after fight (Evolve.pageEvents page)
            let untold = Losses.untold after page.Narration own |> List.map (fun (who, _) -> who.Id)
            own |> List.map (fun (who, loss) -> arm, scenario, page, who.Name, (if List.contains who.Id after.Party then "hero" else "foe"), loss, not (List.contains who.Id untold)))

losses |> List.countBy (fun (arm, _, _, _, side, loss, told) -> arm, side, loss, told) |> List.sort |> List.iter (printfn "%A")

let random = Random 4005
let chosen = losses |> List.sortBy (fun _ -> random.Next()) |> List.truncate 100
let one index (_, _, page: Page, who, side, loss, _) = $"### {index + 1}\nWHAT HAPPENED: {who} ({side}) {loss}\nPAGE: {page.Narration}\n"
File.WriteAllLines(Path.Combine(out, "sample.txt"), chosen |> List.mapi one)
File.WriteAllLines(Path.Combine(out, "sample.key"), chosen |> List.mapi (fun index (arm, scenario, page, _, _, _, told) -> $"{index + 1}\t{arm}\t{scenario}\t{page.Number}\t{told}"))

for arm, scenario, before, page, _ in rounds do
    let count = (Pacing.words page.Narration).Length
    if count < 90 || count > 160 then printfn "LENGTH %s %s p%d: %d words" arm scenario page.Number count
    match fightOf before page with
    | Some fight ->
        match FightMetrics.attackWithoutDice before fight page page.Narration with
        | [] -> ()
        | hits -> printfn "\nATTACK %s %s p%d: %A\nBEAT: %s\nPAGE: %s\n" arm scenario page.Number hits page.Beat page.Narration
    | None -> ()
