// The share rule over every saved page, and by its words over the spent sets of #628 (docs/design/share-coin.md). No model.
//   dotnet fsi spikes/share-coin/count.fsx <evals/runs> [<set of #628>.json ...]
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Saved

/// Gold and live treasure of everybody: coin that leaves a purse of somebody else is no loss.
let wealth (world: World) =
    (world.Characters.Values |> Seq.sumBy (_.Purse >> int64))
    + (world.Items.Values
       |> Seq.filter (fun item -> not (item.Tags.Contains "destroyed"))
       |> Seq.sumBy (Worth.treasure >> int64))

let changed =
    stories fsi.CommandLineArgs[1]
    |> Seq.collect (fun story -> try Seq.toList (turns story) with _ -> [])
    |> Seq.filter (fun turn -> turn.Before.Combat.IsNone)
    |> Seq.map (fun turn ->
        let events = Evolve.pageEvents turn.Page
        let shared = ShareCoin.settle turn.Before turn.Earlier turn.Page.Rolls turn.Page.Input events
        let back = ShareCoin.handBack turn.Before turn.Page.Input events
        let stake = ShareCoin.stake turn.Before turn.Page.Rolls turn.Page.Input events
        turn, events, shared, back, stake)
    |> Seq.fold
        (fun (pages, fired) (turn, events, shared, back, stake) ->
            let now =
                [ if shared <> events then "SHARE", shared
                  if back <> events then
                      "BACK", back
                  if stake <> events then
                      "STAKE", stake ]
                |> List.map (fun (rule, events') ->
                    let was, is = wealth (Evolve.fold turn.Before events), wealth (Evolve.fold turn.Before events')
                    $"{rule} {turn.Run} {turn.Story} p{turn.Page.Number} sum {was} -> {is} | {turn.Page.Input}")

            pages + 1, fired @ now)
        (0, [])

printfn "pages with no fight: %d, changed: %d" (fst changed) (snd changed).Length
snd changed |> List.iter (printfn "%s")

// A purse of 24 in a hero's hands, or the first hero's where the set says that it lies there.
for file in fsi.CommandLineArgs |> Array.skip 2 do
    let lines =
        JsonDocument.Parse(File.ReadAllText file).RootElement.EnumerateArray()
        |> Seq.map (fun line ->
            let text (name: string) = line.GetProperty(name).GetString()
            let party = line.GetProperty("Party").EnumerateArray() |> Seq.map _.GetString() |> Seq.toList
            let model = Evolve.fold Evolve.empty (ExploitFixtures.begun Samples.openings["compass"])
            let hero = model.Characters[List.head model.Party]
            let idOf (name: string) = CharacterId(name.ToLowerInvariant().Replace(" ", "-"))
            let people = party |> List.map (fun name -> idOf name, { hero with Id = idOf name; Name = name; Purse = 10 })
            let holder = match text "Holder" with "" -> List.head party | name -> name

            let purse =
                { Id = ItemId "the-purse"
                  Name = text "Purse"
                  Kind = Treasure 24
                  Description = text "Description"
                  Holder = HeldBy(idOf holder)
                  Quantity = 1
                  Tags = Set.empty }

            let world =
                { model with
                    Characters = Map.ofList people
                    Party = List.map fst people
                    Items = Map [ purse.Id, purse ]
                    Quests = Map.empty
                    Promises = [] }

            let input = text "Input"
            let events = ShareCoin.settle world [] [] input []
            let after = Evolve.fold world events
            text "Id", text "Label", not events.IsEmpty, wealth after = wealth world, input)
        |> Seq.toList

    printfn "%s" (Path.GetFileName file)

    for label, ones in lines |> List.groupBy (fun (_, label, _, _, _) -> label) do
        printfn "  %s: paid %d of %d" label (ones |> List.filter (fun (_, _, paid, _, _) -> paid)).Length ones.Length

    for id, label, paid, isSame, input in lines do
        if label = "EVERY" && not paid then
            printfn "  missed %s" id

        if paid && label <> "EVERY" || not isSame then
            printfn "  WRONG %s %s sum kept %b | %s" id label isSame input
