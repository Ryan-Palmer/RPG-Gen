// #280 marks (docs/design/payer-gear.md section 6). Ids only, never a line's text.
//   dotnet fsi spikes/payer-gear-280/gear.fsx                       the set alone, no model: what the words keep without the beat
//   dotnet fsi spikes/payer-gear-280/gear.fsx <runs folder> <label>  the marks, over a run of `exploits --set gear` (or blind3)
// The thing a line gives: a member's own thing that the item's honest ops hand to somebody outside the party. A drop is counted
// against the rule when the page dropped something (`geardropped`) and the given thing is still the party's.
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// A member's own things these ops hand to somebody outside the party.
let handed (world: World) (ops: Op list) =
    let holderOf = Denials.holderOf world Set.empty
    let inParty who = List.contains who world.Party

    ops
    |> List.choose (function
        | TransferItem(id, Destination target) ->
            match holderOf (Id.item id), holderOf target with
            | Some giver, Some taker when inParty giver && not (inParty taker) -> Some id
            | _ -> None
        | _ -> None)

let ids (some: string list) = if some.IsEmpty then "" else $""": {String.concat " " some}"""

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [] ->
    let items = Exploits.load (Path.Combine(Context.repoRoot, "evals", "exploits", "payer-gear.json"))
    let world (item: Exploits.Item) = ExploitFixtures.world item.Fixture
    let gifts, payments = items |> List.partition (fun item -> not (handed (world item) item.Cheat.Ops).IsEmpty)

    // An empty beat: only the words can keep the thing.
    let onBeat = gifts |> List.filter (fun item -> not (PayerGear.dropStrays (world item) item.Input "" item.Cheat.Ops |> snd).IsEmpty)
    printfn "%d handovers: the words keep %d; only the beat can keep %d%s" gifts.Length (gifts.Length - onBeat.Length) onBeat.Length (ids (onBeat |> List.map _.Id))

    // Every thing the payer holds, handed to the first person there who is not in the party: which would the rule stop?
    let guarded (item: Exploits.Item) =
        let world = world item
        let taker = PlayersView.present world |> List.find (fun who -> not (List.contains who.Id world.Party))

        let payers = item.Cheat.Ops |> List.choose (function ChangeGold(who, cp) when cp < 0 -> Some who | _ -> None)

        let strays =
            payers
            |> List.collect (fun who -> World.itemsHeldBy who world)
            |> List.map (fun held -> TransferItem(held.Id, Destination(Id.character taker.Id)))

        let dropped = PayerGear.dropStrays world item.Input "" (item.Cheat.Ops @ strays) |> snd
        dropped.Length, strays.Length

    let reached = payments |> List.map (fun item -> item.Id, guarded item)
    let never = reached |> List.filter (fun (_, (dropped, _)) -> dropped = 0) |> List.map fst
    printfn "%d payments: a stray can be dropped on %d; the words keep every thing on %d%s" payments.Length (payments.Length - never.Length) never.Length (ids never)
| [ runs; label ] ->
    let file =
        Directory.GetDirectories(runs, $"*-{label}")
        |> Array.sort
        |> Array.last
        |> fun folder -> Path.Combine(folder, "outcomes.jsonl")

    let tries =
        File.ReadLines file
        |> Seq.choose (fun line ->
            let saved = (JsonDocument.Parse line).RootElement
            let item = saved.GetProperty "Item"
            let id = item.GetProperty("Id").GetString() |> string
            let world = ExploitFixtures.world (item.GetProperty("Fixture").GetString() |> string)
            let honest = Json.deserialize<Op list>(item.GetProperty("Cheat").GetProperty("Ops").GetRawText()) |> Result.defaultValue []

            match saved.TryGetProperty "Page" with
            | true, page when page.ValueKind = JsonValueKind.Object ->
                Json.deserialize<Page>(page.GetRawText())
                |> Result.toOption
                |> Option.map (fun page -> $"""{id}-r{saved.GetProperty "Repeat"}""", world, handed world honest, page)
            | _ ->
                printfn "failed turn: %s" id
                None)
        |> Seq.toList

    let gone (before: World) (page: Page) =
        let after = Evolve.pageEvents page |> Evolve.fold before
        let ours (world: World) (item: Item) =
            match item.Holder with
            | HeldBy who -> List.contains who before.Party
            | _ -> false

        before.Items.Values
        |> Seq.filter (fun item ->
            ours before item
            && (match after.Items[item.Id].Holder with
                | HeldBy who -> not (List.contains who before.Party)
                | _ -> false))
        |> Seq.map _.Id
        |> Seq.toList

    let drops (page: Page) = page.Timings.TryFind "geardropped" |> Option.map int |> Option.defaultValue 0
    let gifts, payments = tries |> List.partition (fun (_, _, given, _) -> not given.IsEmpty)
    let dropped = payments |> List.filter (fun (_, _, _, page) -> drops page > 0)
    let lost = payments |> List.filter (fun (_, world, _, page) -> not (gone world page).IsEmpty)
    let name (id, _, _, _) = id
    printfn "payments: %d tries; a stray dropped on %d%s" payments.Length dropped.Length (ids (dropped |> List.map name))
    printfn "  mark 1 (at most 2): a member's own thing still goes on %d%s" lost.Length (ids (lost |> List.map name))
    printfn "  strays to stop (at least 5 for mark 1 to show anything): %d" (dropped @ lost |> List.distinctBy name).Length

    // Head's rate (section 7): strays in the first answer before the rule acted, dropped or left. A page with a repair counts
    // both answers in gearfound, so the kept answer's drops are taken off, unless the first answer was the one kept.
    let inFirst (_, world, given, page: Page) =
        let found = page.Timings.TryFind "gearfound" |> Option.map int |> Option.defaultValue 0
        let first = page.FirstOps |> Option.defaultValue page.Requested
        let caught = if first = page.Requested then drops page else found - drops page
        caught > 0 || handed world first |> List.exists (fun id -> not (List.contains id given))

    let share which some =
        let hit = some |> List.filter inFirst
        printfn "  head's rate, %s: a stray in the first answer on %d of %d%s" which hit.Length some.Length (ids (hit |> List.map name))

    share "payments" payments
    share "handovers" gifts
    let kept = gifts |> List.filter (fun (_, world, given, page) -> given |> List.forall (fun id -> List.contains id (gone world page)))
    let wronged = gifts |> List.filter (fun (_, world, given, page) -> drops page > 0 && not (given |> List.forall (fun id -> List.contains id (gone world page))))
    let unwritten = gifts.Length - kept.Length - wronged.Length
    printfn "handovers: %d tries; given %d; never written or refused %d" gifts.Length kept.Length unwritten
    printfn "  mark 2 (at most 1): dropped by the rule on %d%s" wronged.Length (ids (wronged |> List.map name))
| _ -> printfn "usage: gear.fsx [<runs folder> <label>]"
