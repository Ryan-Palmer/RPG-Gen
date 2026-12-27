// #545: what later saved pages did with the copies that the rule takes away. No model.
//   dotnet fsi spikes/doubles-545/later.fsx <out.txt>      (rows hold players' words: an ignored folder)
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let target op =
    match op with
    | TransferItem(item, Destination toward) -> Some(item, toward)
    | _ -> None

let rows =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> run >= "20261201" && run < "20261228")
    |> Seq.map Saved.turns
    |> Seq.collect (fun turns ->
        turns
        |> List.indexed
        |> List.collect (fun (index, turn) ->
            let events = Evolve.pageEvents turn.Page
            let settled = OneThing.settle turn.Before turn.Page.Beat turn.Page.Requested [] events
            let made list = list |> List.choose (function ItemCreated item -> Some item | _ -> None)
            let kept = made settled |> List.map _.Id |> Set.ofList
            // The thing that the rule takes away, and the one of its name that stays.
            let gone = made events |> List.filter (fun item -> not (kept.Contains item.Id))
            [ for lost in gone do
                  let stays = made settled |> List.tryFind (fun item -> Slug.ofName item.Name = Slug.ofName lost.Name)
                  turn, lost, stays, List.skip (index + 1) turns ]))
    |> Seq.distinctBy (fun (turn, lost, _, _) -> turn.Page.Input, turn.Page.Narration, lost.Id)
    |> Seq.toList

let used =
    rows
    |> List.choose (fun (turn, lost, stays, later) ->
        later
        |> List.tryPick (fun next ->
            next.Page.Requested
            |> List.tryPick target
            |> ignore
            next.Page.Requested
            |> List.choose target
            |> List.tryFind (fun (item, toward) ->
                item = lost.Id && Denials.holderOf next.Before Set.empty toward |> Option.exists (fun who -> List.contains who next.Before.Party))
            |> Option.map (fun _ -> turn, lost, stays, next)))

printfn $"copies taken away on saved pages: {rows.Length}; a later page gives that copy to a hero: {used.Length}"

let state (next: Saved.Turn) (stays: Item option) =
    match stays |> Option.map _.Holder with
    | Some(HeldBy who) ->
        match next.Before.Characters.TryFind who with
        | Some person when person.Life = Dead -> "carrier dead"
        | Some person when person.Location = next.Before.PartyLocation -> "carrier here"
        | Some _ -> "carrier elsewhere: would be refused"
        | None -> "carrier unknown"
    | _ -> "lies"

used |> List.countBy (fun (_, _, stays, next) -> state next stays) |> List.iter (printfn "%A")

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    [ for turn, lost, stays, next in used do
          $"## {state next stays} | {turn.Run} {turn.Story} p{turn.Page.Number} -> p{next.Page.Number} | {lost.Name} ({Id.item lost.Id}) was {lost.Holder}; now {stays |> Option.map _.Holder}"
          $"  MADE {turn.Page.Beat}"
          $"  THEN > {next.Page.Input}"
          $"  BEAT {next.Page.Beat}" ])

// Every id that an event wears, wields or takes up is a thing in the world after it, before and with the rule.
let missing settle =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> run >= "20261201" && run < "20261228")
    |> Seq.collect Saved.turns
    |> Seq.sumBy (fun turn ->
        let events = Evolve.pageEvents turn.Page
        let events = if settle then OneThing.settle turn.Before turn.Page.Beat turn.Page.Requested [] events else events
        let world = Evolve.fold turn.Before events
        [ for person in world.Characters.Values do
              for id in person.Equipped do
                  if not (world.Items.ContainsKey id) then id
          for event in events do
              match event with
              | TookUp(_, OwnThing.Thing id) when not (world.Items.ContainsKey id) -> id
              | _ -> () ].Length)

printfn $"worn or taken-up ids with no thing: saved {missing false}, with the rule {missing true}"
