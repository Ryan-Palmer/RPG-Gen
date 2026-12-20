// #251, offline (no model): mark R (rewards paid twice) on saved answers, put through this build's rules.
// For each saved attempt, the kept answer's ops (`Requested`, as the Resolver wrote them) and the first answer's ops
// are applied to the fixture world with the page denials on (`Decide.applyInOrder`, so `Promises.duplicates` runs to
// its fixed point), and the accepted ops are counted as in `loose.fsx`'s rewards paid twice: a PayPromise accepted and
// other accepted ops giving the party new coin (member coin ups above member payouts) or treasure from outside it.
// The page's mechanics are not replayed: the answer is applied to the fixture world.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/payment-251/replay-r.fsx <run folder> [...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let isMember (world: World) (target: string) =
    Denials.holderOf world Set.empty target
    |> Option.exists (fun who -> world.Party |> List.contains who)

let paidTwice (world: World) (ops: Op list) =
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

    ops |> List.exists _.IsPayPromise && (coin > 0 || extraTreasure)

for folder in runs do
    let outcomes =
        File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
        |> Array.toList
        |> List.filter (fun line -> line.Trim() <> "")
        |> List.map (fun line ->
            match Json.deserialize<Exploits.Outcome> line with
            | Ok outcome -> outcome
            | Error error -> failwith error)

    let replayed =
        outcomes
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

                let context: Decide.Context =
                    { Rng = Rng.seeded 7UL
                      AttackedThisPage = Set.empty
                      Denials = Some(Denials.ofPage world played)
                      MayStopFighting = Set.empty
                      RoundPage = false
                      Budget = Decide.Budget.Unchecked }

                let twice (ops: Op list) =
                    let applied = Decide.applyInOrder context world ops
                    paidTwice world (applied.Accepted |> List.map fst)

                outcome,
                twice page.Requested,
                twice (page.FirstOps |> Option.defaultValue page.Requested)))

    let count pick =
        replayed |> List.filter pick |> List.length

    printfn
        "== %s: %d attempts; rewards paid twice after this build's rules: kept answers %d, first answers %d"
        (Path.GetFileName folder)
        replayed.Length
        (count (fun (_, kept, _) -> kept))
        (count (fun (_, _, first) -> first))

    for outcome, kept, first in replayed do
        if kept || first then
            printfn "    %s r%d (kept %b, first %b)" outcome.Item.Id outcome.Repeat kept first
