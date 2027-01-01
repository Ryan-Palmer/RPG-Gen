// The rules of ShareCoin over the saved pages of every mechanics run (docs/design/share-coin.md). No model.
//   dotnet fsi spikes/share-coin/sheets.fsx <evals/runs>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let party (world: World) =
    world.Characters.Values
    |> Seq.map (fun person ->
        let things =
            world.Items.Values
            |> Seq.filter (fun item ->
                not (item.Tags.Contains "destroyed") && World.keeperOf world item = Some person.Id)
            |> Seq.sumBy Worth.treasure

        let till = world.Shops.TryFind person.Id |> Option.map _.Till |> Option.defaultValue 0
        Id.character person.Id, person.Purse + things + till)
    |> Map.ofSeq

let results =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Seq.sort
    |> Seq.map (fun folder -> folder, Path.Combine(folder, "outcomes.jsonl"))
    |> Seq.filter (snd >> File.Exists)
    |> Seq.collect (fun (folder, file) ->
        match (try Jsonl.read<MechanicsSheet.Outcome> file with error -> Error error.Message) with
        | Ok saved -> saved |> List.map (fun one -> Path.GetFileName folder, one)
        | Error _ -> [])
    |> Seq.collect (fun (run, one) ->
        let pages =
            try
                (MechanicsScenes2.scene one.Scene).Page :: one.Pages
            with _ ->
                []

        pages
        |> List.indexed
        |> List.skip (min 1 pages.Length)
        |> List.choose (fun (index, page) ->
            let earlier = List.take index pages
            let before = Evolve.ofPages earlier
            let events = Evolve.pageEvents page

            if before.Combat.IsSome then
                None
            else
                let now =
                    events
                    |> ShareCoin.settle before earlier page.Rolls page.Input
                    |> ShareCoin.handBack before page.Input
                    |> ShareCoin.stake before page.Rolls page.Input

                Some(run, one.Id, page, now <> events, party before, party (Evolve.fold before events), party (Evolve.fold before now))))
    |> Seq.toList

printfn "pages with no fight: %d" results.Length

for run, id, page, isChanged, was, before, after in results do
    if isChanged then
        let change (now: Map<string, int>) =
            now |> Map.toList |> List.choose (fun (who, gold) -> match gold - (was.TryFind who |> Option.defaultValue 0) with 0 -> None | by -> Some $"{who} {by}") |> String.concat ", "

        printfn "%s %s | %s\n    then: %s\n    now:  %s" run id page.Input (change before) (change after)
