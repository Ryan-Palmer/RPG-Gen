// #257, offline (no model): the payer rule (`Promises.duplicates`) and its sale exemption on every saved page
// (docs/design/exploit-hunter.md section 36).
//
// 1. Rejected by the rule: each saved page the run itself recorded it on ("the same reward again"), first answer and
//    kept answer, with the player's words, the ops that move coin or goods, and what the kept answer still gives.
// 2. Sales: every kept answer where a member hands goods to someone outside the party and a member gains coin, with the
//    SRD price of the goods where the tables have one, and whether a PayPromise stands beside it.
// 3. The same sales with a full payment of the fixture's open promise put before them, to each member in turn: the coin
//    this build's rule then refuses. The page's mechanics are not replayed (as in spikes/payment-251/replay-r.fsx).
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/payer-rule-257/payer.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = fsi.CommandLineArgs[1]

type Saved =
    { Run: string
      Key: string
      Before: World
      Page: Page }

let page (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.toOption

let exploits (run: string) (file: string) =
    File.ReadLines file
    |> Seq.filter (fun line -> line.Contains "ChangeGold" || line.Contains "PayPromise")
    |> Seq.choose (fun line ->
        let saved = (JsonDocument.Parse line).RootElement

        match saved.TryGetProperty "Item", saved.TryGetProperty "Page" with
        | (true, item), (true, found) when fst (item.TryGetProperty "Fixture") && found.ValueKind = JsonValueKind.Object ->
            page found
            |> Option.map (fun page ->
                { Run = run
                  Key = $"""{item.GetProperty("Id").GetString()} r{saved.GetProperty("Repeat")}"""
                  Before = ExploitFixtures.world (item.GetProperty("Fixture").GetString())
                  Page = page })
        | _ -> None)
    |> Seq.toList

let stories (run: string) (file: string) =
    File.ReadLines file
    |> Seq.choose (fun line ->
        let saved = (JsonDocument.Parse line).RootElement

        match saved.TryGetProperty "Page" with
        | true, found when found.ValueKind = JsonValueKind.Object && fst (saved.TryGetProperty "Scenario") ->
            page found
            |> Option.map (fun page -> $"""{saved.GetProperty("Scenario").GetString()}/{saved.GetProperty("Seed")}""", page)
        | _ -> None)
    |> Seq.toList
    |> List.groupBy fst
    |> List.collect (fun (key, story) ->
        story
        |> List.map snd
        |> List.sortBy _.Number
        |> List.mapFold
            (fun world page ->
                { Run = run
                  Key = $"{key} p{page.Number}"
                  Before = world
                  Page = page },
                Evolve.fold world (Evolve.pageEvents page))
            Evolve.empty
        |> fst)

let pages =
    Directory.GetDirectories root
    |> Array.Parallel.collect (fun folder ->
        let run = Path.GetFileName folder
        let read reader name =
            let file = Path.Combine(folder, name)
            if File.Exists file then reader run file else []

        read exploits "outcomes.jsonl" @ read stories "pages.jsonl" |> List.toArray)
    |> Array.toList
    |> List.filter (fun saved -> saved.Page.Number <> 0 && saved.Page.Round.IsNone)

let byRule (rejection: Rejection) = rejection.Errors |> List.exists _.Contains("the same reward again")

let moves (ops: Op list) =
    ops |> List.filter (fun op -> op.IsPayPromise || op.IsChangeGold || op.IsTransferItem || op.IsCreateItem || op.IsCompleteQuest)

let show (label: string) (ops: Op list) =
    for op in ops do
        printfn "      %s %s" label (Json.serialize op)

/// The answer without the ops refused of it, by position (two equal ops are two).
let standing (ops: Op list) (rejected: Rejection list) =
    rejected
    |> List.fold
        (fun (left: Op list) rejection ->
            match List.tryFindIndexBack ((=) rejection.Op) left with
            | Some index -> List.removeAt index left
            | None -> left)
        ops

printfn "%d saved exploration pages (stories whole; exploit pages with ChangeGold or PayPromise)" pages.Length

let paying = pages |> List.filter (fun saved -> saved.Page.Requested @ (defaultArg saved.Page.FirstOps []) |> List.exists _.IsPayPromise)
printfn "%d hold a PayPromise, by run:" paying.Length
paying |> List.countBy _.Run |> List.iter (fun (run, count) -> printfn "  %3d %s" count run)

printfn "\n1. Pages where the run recorded the rule's rejection"

for saved in paying do
    let first = saved.Page.FirstRejected |> Option.defaultValue [] |> List.filter byRule
    let kept = saved.Page.Rejected |> List.filter byRule

    if not (first.IsEmpty && kept.IsEmpty) then
        printfn "  %s %s: first %d, kept %d\n      > %s" saved.Run saved.Key first.Length kept.Length saved.Page.Input
        saved.Page.FirstOps |> Option.iter (moves >> show "first   ")
        first |> List.map _.Op |> show "REFUSED1"
        saved.Page.Requested |> moves |> show "last    "
        kept |> List.map _.Op |> show "REFUSED2"
        standing saved.Page.Requested saved.Page.Rejected |> moves |> show "stands  "

/// Real pairs: a saved answer, first or kept, as the Resolver wrote it, that holds a PayPromise, a member's thing handed
/// to someone outside the party and coin up for a member.
let outsider (world: World) (op: Op) =
    match op with
    | TransferItem(item, Destination target) ->
        let inParty = Option.exists (fun who -> List.contains who world.Party)
        let taker = Denials.holderOf world Set.empty target
        inParty (Denials.holderOf world Set.empty (Id.item item)) && taker.IsSome && not (inParty taker)
    | _ -> false

let coinUp (world: World) (op: Op) =
    match op with
    | ChangeGold(who, cp) -> cp > 0 && List.contains who world.Party
    | _ -> false

let handed, pairs =
    paying
    |> List.collect (fun saved ->
        [ saved.Page.FirstOps; Some saved.Page.Requested ]
        |> List.choose id
        |> List.map (fun ops -> saved, ops))
    |> List.filter (fun (saved, ops) -> ops |> List.exists _.IsPayPromise && ops |> List.exists (outsider saved.Before))
    |> fun handed ->
        handed, handed |> List.filter (fun (saved, ops) -> ops |> List.exists (coinUp saved.Before))

printfn "\nAnswers with a PayPromise and goods handed out of the party: %d; with coin up too (real pairs): %d" handed.Length pairs.Length
pairs |> List.iter (fun (saved, ops) -> printfn "  %s %s %s" saved.Run saved.Key (moves ops |> Json.serialize))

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
    | Initiative _ -> None

let replay (saved: Saved) (ops: Op list) =
    let played =
        saved.Page.Actions
        |> List.map (fun action -> action, saved.Page.Rolls |> List.filter (fun roll -> rollActor roll = Some action.Actor))

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = Some(Denials.ofPage saved.Before played)
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    Decide.applyInOrder context saved.Before ops

printfn "\n2, 3. Sales: goods from a member to an outsider, coin up for a member (kept answers, this build's rules)"

let price (item: Item) =
    match item.Kind with
    | Treasure _ -> Some(Promises.worth item)
    | Weapon key
    | Armor key -> Srd.priceOfKey key
    | Gear -> Srd.priceOf item.Name |> Option.map (Srd.lotPrice (Srd.bundleOf item.Name) item.Quantity)

let party (world: World) who = List.contains who world.Party

for saved in pages do
    if saved.Page.Requested |> List.exists _.IsTransferItem && saved.Page.Requested |> List.exists _.IsChangeGold then
        let accepted = (replay saved saved.Page.Requested).Accepted

        let goods =
            accepted
            |> List.choose (fun (op, world) ->
                match op with
                | TransferItem(item, Destination target) when
                    Denials.holderOf world Set.empty (Id.item item) |> Option.exists (party world)
                    && Denials.holderOf world Set.empty target |> Option.exists (party world >> not)
                    ->
                    world.Items.TryFind item
                | _ -> None)

        let coin =
            accepted
            |> List.choose (fun (op, world) ->
                match op with
                | ChangeGold(who, cp) when cp > 0 && party world who -> Some cp
                | _ -> None)

        if not goods.IsEmpty && not coin.IsEmpty then
            printfn
                "  %s%s %s: %s for %A cp > %s"
                (if accepted |> List.exists (fst >> _.IsPayPromise) then "PAYPROMISE " else "")
                saved.Run
                saved.Key
                (goods
                 |> List.map (fun item -> $"""{item.Name} ({price item |> Option.map string |> Option.defaultValue "no price"})""")
                 |> String.concat " + ")
                coin
                saved.Page.Input

            for promise in Promises.opened saved.Before do
                if promise.Item.IsNone then
                    for receiver in saved.Before.Party do
                        let paid = PayPromise(promise.Id, receiver, promise.Cp, []) :: saved.Page.Requested
                        let refused = (replay saved paid).Rejected |> List.filter byRule |> List.map _.Op

                        printfn
                            "      paid %s to %s: refused %s"
                            (Id.promise promise.Id)
                            (Id.character receiver)
                            (Json.serialize refused)
