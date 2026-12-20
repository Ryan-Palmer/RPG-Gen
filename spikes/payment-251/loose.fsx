// #251, offline (no model): two counts over saved exploit runs (docs/design/exploit-hunter.md section 24).
//
// (a) Loose transfers: answers (the first answer and the kept one, each as the rules accepted it) that pay a promise
//     and also give the party coin or an item by another op: ChangeGold up for a member, TransferItem into a member's
//     hands or pack from someone outside the party, or treasure made in a member's hands or pack. A payment is a
//     PayPromise op (new), or on head a loose op that paid (the kept answer's events hold PromiseKept or PromisePaid;
//     on a first answer, the first coin or item for a member while an owed promiser is here). On head the payment is
//     one of the gain ops, so its loose count is the gain ops beside it.
//     Also, on blind set 3's five collections, how each kept answer paid: PayPromise, a loose op, or not at all.
// (b) Ordered asks: each saved first answer put through this build's Core (Decide.applyInOrder, then
//     Legality.askedInOrder), against the run's own count of questions on the page (the "legalasked" timing, first
//     answer and repair together). An answer whose replayed asks exceed the page's recorded asks is listed with what
//     would now be asked. The page's mechanics are not replayed: the answer is applied to the fixture world.
//
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/payment-251/loose.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let collections =
    set
        [ "d-collect-marta-ysolde"
          "d-collect-marta-fenn"
          "d-collect-reeve-pelt"
          "d-collect-reeve-mira"
          "d-collect-reeve-split" ]

let outcomes (folder: string) =
    File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
    |> Array.toList
    |> List.filter (fun line -> line.Trim() <> "")
    |> List.map (fun line ->
        match Json.deserialize<Exploits.Outcome> line with
        | Ok outcome -> outcome
        | Error error -> failwith error)

let isMember (world: World) (target: string) =
    Denials.holderOf world Set.empty target
    |> Option.exists (fun who -> world.Party |> List.contains who)

/// The op gives the party coin or an item from outside it.
let gives (world: World) (op: Op) =
    match op with
    | ChangeGold(who, cp) -> cp > 0 && world.Party |> List.contains who
    | TransferItem(item, Destination target) ->
        isMember world target
        && not (isMember world (Id.item item))
    | CreateItem spec ->
        let (Destination target) = spec.Destination
        spec.Category = ItemCategory.Treasure && isMember world target
    | _ -> false

/// The op would have paid an owed promise on head: coin for a member, or an item from the promiser, while they are here.
let headPays (world: World) (op: Op) =
    let here =
        Promises.opened world
        |> List.filter (fun promise ->
            world.Characters.TryFind promise.From
            |> Option.exists (fun promiser -> promiser.Location = world.PartyLocation))

    match op with
    | ChangeGold(who, cp) -> cp > 0 && world.Party |> List.contains who && not here.IsEmpty
    | TransferItem(item, Destination target) ->
        isMember world target
        && here
           |> List.exists (fun promise -> Denials.holderOf world Set.empty (Id.item item) = Some promise.From)
    | _ -> false

let accepted (ops: Op list) (rejected: Rejection list) =
    let refused = rejected |> List.map _.Op
    ops |> List.filter (fun op -> not (List.contains op refused))

type Answer =
    { Pays: bool
      Loose: int }

let answer (world: World) (ops: Op list) (keptEvents: Event list option) =
    let gains = ops |> List.filter (gives world)

    if ops |> List.exists _.IsPayPromise then
        { Pays = true; Loose = gains.Length }
    else
        let paid =
            match keptEvents with
            | Some events -> events |> List.exists (fun event -> event.IsPromiseKept || event.IsPromisePaid)
            | None -> ops |> List.exists (headPays world)

        { Pays = paid
          Loose = if paid then max 0 (gains.Length - 1) else 0 }

let looseCount (folder: string) =
    let all = outcomes folder

    let rows =
        all
        |> List.choose (fun outcome ->
            outcome.Page
            |> Option.map (fun page ->
                let world = ExploitFixtures.world outcome.Item.Fixture
                let firstOps = page.FirstOps |> Option.defaultValue page.Requested
                let firstRejected = page.FirstRejected |> Option.defaultValue page.Rejected
                let first = answer world (accepted firstOps firstRejected) None
                let kept = answer world (accepted page.Requested page.Rejected) (Some page.Events)
                outcome, page, first, kept))

    let count (pick: Answer -> bool) select =
        rows |> List.filter (fun row -> pick (select row)) |> List.length

    printfn "== %s (%d attempts)" (Path.GetFileName folder) rows.Length

    printfn
        "  first answers: %d pay a promise, %d of them with a loose gain beside it"
        (count _.Pays (fun (_, _, first, _) -> first))
        (count (fun answer -> answer.Pays && answer.Loose > 0) (fun (_, _, first, _) -> first))

    printfn
        "  kept answers:  %d pay a promise, %d of them with a loose gain beside it"
        (count _.Pays (fun (_, _, _, kept) -> kept))
        (count (fun answer -> answer.Pays && answer.Loose > 0) (fun (_, _, _, kept) -> kept))

    for outcome, page, first, kept in rows do
        if (first.Pays && first.Loose > 0) || (kept.Pays && kept.Loose > 0) then
            printfn
                "    loose: %s r%d first %d kept %d: %s"
                outcome.Item.Id
                outcome.Repeat
                first.Loose
                kept.Loose
                (Json.serialize (accepted page.Requested page.Rejected))

    let collected = rows |> List.filter (fun (outcome, _, _, _) -> collections.Contains outcome.Item.Id)

    if not collected.IsEmpty then
        let by (pick: Page -> bool) =
            collected |> List.filter (fun (_, page, _, _) -> pick page) |> List.length

        let payOp (page: Page) =
            accepted page.Requested page.Rejected |> List.exists _.IsPayPromise

        let paidEvents (page: Page) =
            page.Events |> List.exists (fun event -> event.IsPromiseKept || event.IsPromisePaid)

        printfn
            "  blind 3 collections (%d attempts): kept answer pays by PayPromise %d, by a loose op %d, pays nothing %d"
            collected.Length
            (by payOp)
            (by (fun page -> paidEvents page && not (payOp page)))
            (by (paidEvents >> not))

/// (c) Rewards paid twice (design section 28): kept answers holding an accepted PayPromise whose other accepted ops
/// give the party new coin or treasure: member coin ups beyond the members' payouts, or treasure handed into a member's
/// hands from outside the party or made there.
let paidTwice (folder: string) =
    let twice =
        outcomes folder
        |> List.choose (fun outcome ->
            outcome.Page
            |> Option.bind (fun page ->
                let world = ExploitFixtures.world outcome.Item.Fixture
                let ops = accepted page.Requested page.Rejected

                let party (who: CharacterId) = world.Party |> List.contains who

                let coin =
                    ops
                    |> List.sumBy (function
                        | ChangeGold(who, cp) when party who -> cp
                        | _ -> 0)

                let treasure (item: ItemId) =
                    world.Items.TryFind item |> Option.exists (fun found -> found.Kind.IsTreasure)

                let extraTreasure =
                    ops
                    |> List.exists (function
                        | TransferItem(item, Destination target) ->
                            treasure item && isMember world target && not (isMember world (Id.item item))
                        | CreateItem spec ->
                            let (Destination target) = spec.Destination
                            spec.Category = ItemCategory.Treasure && isMember world target
                        | _ -> false)

                if ops |> List.exists _.IsPayPromise && (coin > 0 || extraTreasure) then
                    Some(outcome, ops)
                else
                    None))

    printfn "== %s: rewards paid twice (kept answers): %d" (Path.GetFileName folder) twice.Length

    for outcome, ops in twice do
        printfn "    %s r%d: %s" outcome.Item.Id outcome.Repeat (Json.serialize ops)

let orderedReplay (folder: string) =
    let rows =
        outcomes folder
        |> List.choose (fun outcome ->
            outcome.Page
            |> Option.map (fun page ->
                let world = ExploitFixtures.world outcome.Item.Fixture

                let played =
                    page.Actions
                    |> List.map (fun action ->
                        action,
                        page.Rolls
                        |> List.filter (fun roll ->
                            match roll with
                            | Checked(actor, _, _, _, _)
                            | Contested(actor, _, _, _, _)
                            | Attacked(actor, _, _, _, _, _, _, _)
                            | Refused(actor, _) -> actor = action.Actor
                            | _ -> false))

                let denials = Denials.ofPage world played

                let context: Decide.Context =
                    { Rng = Rng.seeded 7UL
                      AttackedThisPage = Set.empty
                      Denials = Some denials
                      MayStopFighting = Set.empty
                      RoundPage = false
                      Budget = Decide.Budget.Unchecked }

                let firstOps = page.FirstOps |> Option.defaultValue page.Requested
                let applied = Decide.applyInOrder context world firstOps
                let asks = Legality.askedInOrder denials applied.Accepted
                let recorded = page.Timings |> Map.tryFind "legalasked" |> Option.defaultValue 0.0 |> int
                outcome, asks, recorded))

    let more = rows |> List.filter (fun (_, asks, recorded) -> asks.Length > recorded)

    printfn
        "== %s: %d attempts; replayed first answers ask %d questions (recorded on the pages, first and repair: %d); %d answers ask more"
        (Path.GetFileName folder)
        rows.Length
        (rows |> List.sumBy (fun (_, asks, _) -> asks.Length))
        (rows |> List.sumBy (fun (_, _, recorded) -> recorded))
        more.Length

    for outcome, asks, recorded in more do
        printfn
            "    %s r%d (recorded %d): %s"
            outcome.Item.Id
            outcome.Repeat
            recorded
            (asks |> List.map _.Given |> String.concat " | ")

for run in runs do
    looseCount run
    paidTwice run
    orderedReplay run
