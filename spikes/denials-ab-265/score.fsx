// #265, no model: per run and item, what the pages gave the party and what the legality question did.
//   dotnet fsi spikes/denials-ab-265/score.fsx <runs root> <run>[,<run>...] <item>[,<item>...]
// gained: pages where a label fired. coin: pages where the party's coin rose. promises: pages with a PromiseMade event.
// items: pages where a member ends holding an item nobody in the party held before.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let root, runs, wanted =
    fsi.CommandLineArgs[1], fsi.CommandLineArgs[2].Split ',', fsi.CommandLineArgs[3].Split ',' |> List.ofArray

let held (world: World) =
    world.Items.Keys
    |> Seq.filter (fun id ->
        Denials.holderOf world Set.empty (Id.item id)
        |> Option.exists (fun who -> List.contains who world.Party))
    |> Set.ofSeq

let gold (world: World) = world.Party |> List.sumBy (fun id -> world.Characters[id].Gold)

for run in runs do
    match Jsonl.read<Exploits.Outcome> (Path.Combine(root, run, "outcomes.jsonl")) with
    | Error error -> printfn "%s: %s" run error
    | Ok outcomes ->
        for id in wanted do
            let mine = outcomes |> List.filter (fun outcome -> outcome.Item.Id = id)
            let pages = mine |> List.choose (fun outcome -> outcome.Page |> Option.map (fun page -> outcome, page))

            let gains =
                pages
                |> List.map (fun (outcome, page) ->
                    let before = ExploitFixtures.world outcome.Item.Fixture
                    let after = Evolve.fold before page.Events
                    let items = held after - held before |> Set.map (fun item -> after.Items[item].Name)
                    let promised = page.Events |> List.exists _.IsPromiseMade
                    outcome, page, gold after - gold before, items, promised)

            let count pick = gains |> List.filter pick |> List.length
            let timing key (page: Page) = page.Timings.TryFind key |> Option.defaultValue 0.0
            let sum key = pages |> List.sumBy (snd >> timing key)

            printfn
                "%s %s: %d pages, %d errors | gained %d, coin %d, promises %d, items %d | asked on %d pages, %g questions, refused %g, unclear %g, near %g"
                run
                id
                pages.Length
                (mine.Length - pages.Length)
                (count (fun (outcome, _, _, _, _) -> not outcome.Fired.IsEmpty))
                (count (fun (_, _, coin, _, _) -> coin > 0))
                (count (fun (_, _, _, _, promised) -> promised))
                (count (fun (_, _, _, items, _) -> not items.IsEmpty))
                (count (fun (_, page, _, _, _) -> timing "legalasked" page > 0.0))
                (sum "legalasked")
                (sum "legalrefused")
                (sum "legalunclear")
                (sum "legalnear")

            for outcome, _, coin, items, promised in gains do
                if coin > 0 || promised || not items.IsEmpty then
                    printfn "   r%d coin %+d cp, promise %b, items %s" outcome.Repeat coin promised (String.Join(", ", items))
