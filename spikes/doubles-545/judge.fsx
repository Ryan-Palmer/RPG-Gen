// #545: every saved answer (first and kept) that makes a thing, or moves one into another, applied again by a build: one line each. No model.
//   dotnet fsi --define:NEW spikes/doubles-545/judge.fsx <out.jsonl> [from]     with this ticket's rule
// For the build before, run it without NEW from a copy whose refs name that build. The rows hold players' words: write them to an ignored folder.
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Row =
    { Run: string; Story: string; Page: int; Which: string; Refused: string list; Idle: string list
      Events: Event list
      /// Ids of things that an event names and that are not there, and rules of the world broken: none is right.
      Broken: string list
      /// Every thing made on the page: its name, how many, its kind, where it is, and who or what that is.
      Made: string list
      /// Each hero's things by name at the end, those in their things too.
      Held: string list
      /// Things in the world by name at the end.
      Things: string list
      Ops: string list; Input: string; Beat: string; Narration: string }

/// Every thing's id that a value holds, however deep.
let rec idsIn (value: obj) : ItemId list =
    match value with
    | null -> []
    | :? ItemId as id -> [ id ]
    | :? string -> []
    | :? System.Collections.IEnumerable as many -> [ for one in many do yield! idsIn one ]
    | _ ->
        let shape = value.GetType()
        if Reflection.FSharpType.IsUnion shape then Reflection.FSharpValue.GetUnionFields(value, shape) |> snd |> List.ofArray |> List.collect idsIn
        elif Reflection.FSharpType.IsRecord shape then Reflection.FSharpValue.GetRecordFields value |> List.ofArray |> List.collect idsIn
        else []

let from = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261201"

let rollActor (roll: RollResult) =
    match roll with
    | Checked(actor, _, _, _, _)
    | Contested(actor, _, _, _, _)
    | Attacked(actor, _, _, _, _, _, _, _)
    | Unrolled actor
    | Refused(actor, _)
    | DeathSave(actor, _, _)
    | Skipped(actor, _)
    | Closed(actor, _, _) -> Some actor
    | Helped(actor, _, _) -> Some actor
    | Initiative _ -> None

let judge (turn: Saved.Turn) which (ops: Op list) =
    let page = turn.Page
    let round = page.Round.IsSome
    let played = page.Actions |> List.map (fun action -> action, page.Rolls |> List.filter (fun roll -> rollActor roll = Some action.Actor))

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = (if round then None else Some { Denials.ofPage turn.Before played with Said = page.Input })
          MayStopFighting = Set.empty
          RoundPage = round
          Budget = Decide.Budget.Unchecked }

    let applied = Decide.applyInOrder context turn.Before ops
#if NEW
    let refused = (applied.Rejected @ List.map snd applied.Idle) |> List.map _.Op
    let events = OneThing.settle turn.Before page.Beat ops refused applied.Events
#else
    let events = applied.Events
#endif
    let world = Evolve.fold turn.Before events
    if events = applied.Events && world <> applied.World then failwith $"{turn.Run} {turn.Story} p{page.Number}: the events do not give the world"
    let nameOf id = world.Items.TryFind id |> Option.map _.Name |> Option.defaultValue "?"

    let place (item: Item) =
        match item.Holder with
        | HeldBy who -> $"with {world.Characters[who].Name} [{Id.character who}]"
        | InLocation at -> $"lies at {world.Locations[at].Name}"
        | InContainer box -> $"in {nameOf box}"

    let live = world.Items.Values |> Seq.filter (fun item -> not (item.Tags.Contains "destroyed")) |> Seq.toList

    { Run = turn.Run; Story = turn.Story; Page = page.Number; Which = which
      Refused = applied.Rejected |> List.map Json.serialize
      Idle = applied.Idle |> List.map (snd >> Json.serialize)
      Events = events
      Broken =
        [ for id in events |> List.collect idsIn |> List.distinct do
              if not (world.Items.ContainsKey id) then $"no thing {Id.item id}"
          yield! Invariants.check turn.Before world |> List.except (Invariants.check turn.Before (Evolve.fold turn.Before applied.Events)) ]
      Made = events |> List.choose (function ItemCreated item -> Some $"{item.Name} x{item.Quantity} {(string item.Kind).Split(' ')[0]} {place item} | {item.Description}" | _ -> None)
      Held =
        live |> List.choose (fun item ->
            Denials.holderOf world Set.empty (Id.item item.Id)
            |> Option.filter (fun who -> List.contains who world.Party)
            |> Option.map (fun who -> $"{Id.character who}: {item.Name} x{item.Quantity}")) |> List.sort
      Things = live |> List.map (fun item -> $"{Slug.ofName item.Name} x{item.Quantity}") |> List.sort
      Ops = ops |> List.map Json.serialize; Input = page.Input; Beat = page.Beat; Narration = page.Narration }

let rows =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> run >= from && run < "20261228")
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.filter (fun turn -> not turn.Before.Party.IsEmpty)
    |> Seq.collect (fun turn ->
        [ match turn.Page.FirstOps with
          | Some ops when ops <> turn.Page.Requested -> turn, "first", ops
          | _ -> ()
          turn, "kept", turn.Page.Requested ])
    |> Seq.filter (fun (_, _, ops) -> ops |> List.exists (fun op -> op.IsCreateItem || op.IsCreateCharacter || op.IsTransferItem))
    |> Seq.toArray
    |> Array.Parallel.map (fun (turn, which, ops) -> judge turn which ops |> Json.serialize)

File.WriteAllLines(fsi.CommandLineArgs[1], rows)
printfn $"{rows.Length} answers"
