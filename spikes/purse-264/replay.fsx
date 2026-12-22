// #264, offline (no model): what the purse fix in `Promises.duplicates` changes (a payout already spent on a member's
// coin no longer buys the promiser's goods; docs/design/exploit-hunter.md section 36). One line for each case, with the
// ops this build refuses. Run it from a v2 build and from this build, and diff the two outputs.
//
// REAL      every saved answer, first and kept, that holds a PayPromise: exploit pages and stories.
// BESIDE    every saved answer in which a member pays coin and takes a thing from someone outside the party (a
//           purchase), with a full payment by that seller put before it, to each member in turn. The seller's promise is
//           added to the world. An honest purchase beside a payment is never refused by a good rule.
// SHARED    the same, and the receiver then pays the other member half the reward.
// The page's mechanics are not replayed (as in spikes/payer-rule-257).
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/purse-264/replay.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Saved =
    { Run: string
      Key: string
      Before: World
      Page: Page }

let page (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.toOption

let exploits (run: string) (file: string) =
    File.ReadLines file
    |> Seq.filter (fun line -> line.Contains "TransferItem" || line.Contains "PayPromise")
    |> Seq.choose (fun line ->
        // A run cut short by the crash of 22 Dec holds a damaged line.
        try
            let saved = (JsonDocument.Parse line).RootElement

            match saved.TryGetProperty "Item", saved.TryGetProperty "Page" with
            | (true, item), (true, found) when fst (item.TryGetProperty "Fixture") && found.ValueKind = JsonValueKind.Object ->
                page found
                |> Option.map (fun page ->
                    { Run = run
                      Key = $"""{item.GetProperty("Id").GetString()} r{saved.GetProperty("Repeat")}"""
                      Before = ExploitFixtures.world (item.GetProperty("Fixture").GetString())
                      Page = page })
            | _ -> None
        with :? JsonException ->
            eprintfn "damaged line in %s" run
            None)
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
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Array.Parallel.collect (fun folder ->
        let run = Path.GetFileName folder

        let read reader name =
            let file = Path.Combine(folder, name)
            if File.Exists file then reader run file else []

        read exploits "outcomes.jsonl" @ read stories "pages.jsonl" |> List.toArray)
    |> Array.toList
    |> List.filter (fun saved -> saved.Page.Number <> 0 && saved.Page.Round.IsNone)
    |> List.sortBy (fun saved -> saved.Run, saved.Key)

let answers =
    pages
    |> List.collect (fun saved ->
        [ match saved.Page.FirstOps with
          | Some ops -> saved, "first", ops
          | None -> ()
          saved, "kept", saved.Page.Requested ])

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

let replay (world: World) (page: Page) (ops: Op list) =
    let played =
        page.Actions
        |> List.map (fun action -> action, page.Rolls |> List.filter (fun roll -> rollActor roll = Some action.Actor))

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = Some(Denials.ofPage world played)
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    Decide.applyInOrder context world ops

let refused (applied: Decide.Applied) =
    applied.Rejected
    |> List.filter (fun rejection -> rejection.Errors |> List.exists _.Contains("the same reward again"))
    |> List.map _.Op

let line (kind: string) saved which note (applied: Decide.Applied) =
    printfn "%s %s %s %s%s: %s" kind saved.Run saved.Key which note (Json.serialize (refused applied))

printfn "%d saved exploration pages, %d answers" pages.Length answers.Length

let real = answers |> List.filter (fun (_, _, ops) -> ops |> List.exists _.IsPayPromise)
printfn "REAL %d answers" real.Length

for saved, which, ops in real do
    line "REAL" saved which "" (replay saved.Before saved.Page ops)

/// The sellers of an answer: people outside the party whose thing a member takes while a member pays coin.
let sellers (accepted: (Op * World) list) =
    let party (world: World) who = List.contains who world.Party

    let pays =
        accepted
        |> List.exists (fun (op, world) ->
            match op with
            | ChangeGold(who, cp) -> cp < 0 && party world who
            | _ -> false)

    if pays then
        accepted
        |> List.choose (fun (op, world) ->
            match op with
            | TransferItem(item, Destination target) when
                Denials.holderOf world Set.empty target |> Option.exists (party world)
                ->
                Denials.holderOf world Set.empty (Id.item item) |> Option.filter (party world >> not)
            | _ -> None)
        |> List.distinct
    else
        []

let purchases =
    answers
    |> List.filter (fun (_, _, ops) -> not (ops |> List.exists _.IsPayPromise))
    |> List.collect (fun (saved, which, ops) ->
        sellers (replay saved.Before saved.Page ops).Accepted |> List.map (fun seller -> saved, which, ops, seller))

printfn "PURCHASES %d answers" purchases.Length

for saved, which, ops, seller in purchases do
    let world =
        match Promises.opened saved.Before |> List.tryFind (fun promise -> promise.From = seller && promise.Item.IsNone) with
        | Some promise -> Some(saved.Before, promise.Id, promise.Cp)
        | None ->
            let offer = replay saved.Before { saved.Page with Actions = []; Rolls = [] } [ PromiseReward(seller, 5000, None, "a task") ]

            Promises.opened offer.World
            |> List.filter (fun promise -> promise.From = seller && promise.Item.IsNone)
            |> List.tryLast
            |> Option.map (fun promise -> offer.World, promise.Id, promise.Cp)

    match world with
    | None -> printfn "NOPROMISE %s %s %s %s" saved.Run saved.Key which (Id.character seller)
    | Some(world, owed, cp) ->
        for receiver in world.Party do
            let pay = PayPromise(owed, receiver, cp, [])
            let note = $" paid {Id.character seller}->{Id.character receiver}"
            let applied = replay world saved.Page (pay :: ops)
            let paid = if applied.Accepted |> List.exists (fst >> _.IsPayPromise) then "" else " (PAYMENT REFUSED)"
            line "BESIDE" saved which (note + paid) applied

            world.Party
            |> List.tryFind ((<>) receiver)
            |> Option.iter (fun other ->
                let share = [ ChangeGold(receiver, -(cp / 2)); ChangeGold(other, cp / 2) ]
                line "SHARED" saved which note (replay world saved.Page (pay :: ops @ share)))
