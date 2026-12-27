// #545: every thing made twice in one answer, sorted by how the answer wrote it, and every thing put inside another thing. No model.
//   dotnet fsi spikes/doubles-545/shapes.fsx <out folder> [from]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let out = fsi.CommandLineArgs[1]
let from = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261201"

type Row =
    { Run: string; Story: string; Page: int; Round: bool; Shape: string; Thing: string; Ops: string list
      Input: string; Beat: string; Narration: string }

let kindOf (item: Item) =
    match item.Kind with
    | Weapon _ -> "weapon"
    | Armor _ -> "armour"
    | Treasure _ -> "treasure"
    | Gear -> "gear"

let rows (turn: Saved.Turn) =
    let page = turn.Page
    let refused = page.Rejected |> List.map _.Op
    let ops = page.Requested |> List.filter (fun op -> not (List.contains op refused))
    let row shape thing (shown: Op list) =
        { Run = turn.Run; Story = turn.Story; Page = page.Number; Round = page.Round.IsSome; Shape = shape; Thing = thing
          Ops = shown |> List.map Json.serialize; Input = page.Input; Beat = page.Beat; Narration = page.Narration }
    let made = page.Events |> List.choose (function ItemCreated item -> Some item | _ -> None)
    let fresh = page.Events |> List.choose (function CharacterCreated person -> Some person.Id | _ -> None) |> Set.ofList

    let carriers slug =
        ops |> List.filter (function
            | CreateCharacter spec -> spec.Carrying |> List.exists (fun name -> Slug.ofName name = slug)
            | _ -> false)

    let creates slug = ops |> List.filter (function CreateItem spec -> Slug.ofName spec.Name = slug | _ -> false)

    [ for slug, items in made |> List.groupBy (_.Name >> Slug.ofName) do
          if items.Length > 1 then
              let holders = items |> List.map (fun item -> match item.Holder with HeldBy who when fresh.Contains who -> "new person" | HeldBy _ -> "person" | InLocation _ -> "place" | InContainer _ -> "in thing") |> List.countBy id |> List.sort |> List.map (fun (name, count) -> $"{count} {name}") |> String.concat " + "
              row $"twice: {(creates slug).Length} CreateItem, {(carriers slug).Length} carriers; {holders}" slug (creates slug @ carriers slug)

      for item in made do
          match item.Holder with
          | InContainer box ->
              match turn.After.Items.TryFind box with
              | Some box -> row $"made inside {kindOf box}" $"{item.Name} IN {box.Name}" (creates (Slug.ofName item.Name))
              | None -> ()
          | _ -> ()

      for event in page.Events do
          match event with
          | ItemTransferred(item, InContainer box) ->
              match turn.After.Items.TryFind item, turn.After.Items.TryFind box with
              | Some item, Some box -> row $"moved inside {kindOf box}" $"{item.Name} IN {box.Name}" (ops |> List.filter (function TransferItem(id, _) -> id = item.Id | _ -> false))
              | _ -> ()
          | _ -> () ]

let turns =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> run >= from)
    |> Seq.collect Saved.turns
    |> Seq.map (fun turn -> (turn.Page.Input, turn.Page.Narration), (turn.Run, rows turn))
    |> Seq.distinctBy fst
    |> Seq.map snd
    |> Seq.toList

let all = turns |> List.collect snd
Directory.CreateDirectory out |> ignore
File.WriteAllLines(Path.Combine(out, "shapes.jsonl"), all |> List.map Json.serialize)
printfn $"{turns.Length} different turn pages"
for (round, shape), group in all |> List.groupBy (fun row -> row.Round, row.Shape) |> List.sortByDescending (snd >> List.length) do
    let story row = (row.Story.Split '/')[0], row.Page, row.Thing
    printfn $"{group.Length, 5}  {group |> List.distinctBy story |> List.length, 4} different  round {round}  {shape}"
