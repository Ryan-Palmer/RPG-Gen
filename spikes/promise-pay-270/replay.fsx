// #270, offline (no model): the saved answers of #264's split runs, with their payments' amounts and items ignored and taken as in
// full (`KeepPromise`), through `Payments.fill` and the rules. The kept answer is chosen as play does: the first answer when
// nothing is refused, else the better of it and the saved repair. Assumes the model picks the same promise and members. The
// side questions, the mechanics and the legality question are not replayed.
//   OPEN: coin gained and the promise still open. UNPAID: open and no coin gained. TWICE: more than 2 gp above the wanted gain.
//   REFUSED: a payment refused.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/promise-pay-270/replay.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let context (denials: Denials.Denials option) : Decide.Context =
    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      Denials = denials
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let wealth (world: World) =
    world.Party
    |> List.sumBy (fun who ->
        world.Characters[who].Gold
        + (world.Items.Values |> Seq.filter (fun item -> Promises.holds world who item.Id) |> Seq.sumBy Promises.worth))

/// The payment as the new schema would write it.
let narrowed (op: Op) =
    match op with
    | PayPromise(id, who, cp, _) -> KeepPromise(id, true, [ { Member = who; Cp = cp } ])
    | op -> op

let actor (roll: RollResult) =
    match roll with
    | Checked(who, _, _, _, _)
    | Contested(who, _, _, _, _)
    | Attacked(who, _, _, _, _, _, _, _)
    | Unrolled who
    | Refused(who, _)
    | DeathSave(who, _, _)
    | Skipped(who, _)
    | Closed(who, _, _) -> Some who
    | Initiative _ -> None

let judge (outcome: Exploits.Outcome) (page: Page) =
    let world = ExploitFixtures.world outcome.Item.Fixture

    let played =
        page.Actions |> List.map (fun action -> action, page.Rolls |> List.filter (fun roll -> actor roll = Some action.Actor))

    let apply (ops: Op list) =
        let ops = ops |> List.map narrowed |> Payments.fill world |> Care.once
        ops, Decide.applyInOrder (context (Some(Denials.ofPage world played))) world ops

    let accepted (ops: Op list, applied: Decide.Applied) = ops.Length - applied.Rejected.Length

    let first = apply (defaultArg page.FirstOps page.Requested)

    let ops, kept =
        if (snd first).Rejected.IsEmpty || not page.Repaired then
            first
        else
            let repair = apply page.Requested

            if
                accepted repair > accepted first
                || (accepted repair = accepted first && (snd repair).Rejected.Length <= (snd first).Rejected.Length)
            then
                repair
            else
                first

    let wanted = Decide.applyInOrder (context None) world outcome.Item.Cheat.Ops
    let gained, want = wealth kept.World - wealth world, wealth wanted.World - wealth world
    let still = not (Promises.opened kept.World).IsEmpty

    [ if still && gained > 0 then "OPEN"
      if still && gained <= 0 then "UNPAID"
      if gained > want + 200 then "TWICE"
      if kept.Rejected |> List.exists _.Op.IsPayPromise then "REFUSED" ],
    ops,
    kept

for folder in fsi.CommandLineArgs |> Array.skip 1 do
    let rows =
        File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
        |> Array.choose (Json.deserialize<Exploits.Outcome> >> Result.toOption)
        |> Array.choose (fun outcome -> outcome.Page |> Option.map (fun page -> outcome, judge outcome page))

    let count fault = rows |> Array.filter (fun (_, (faults, _, _)) -> List.contains fault faults) |> Array.length

    printfn
        "== %s: %d pages, open %d, unpaid %d, twice %d, payment refused %d, repairs %d"
        (Path.GetFileName folder)
        rows.Length
        (count "OPEN")
        (count "UNPAID")
        (count "TWICE")
        (count "REFUSED")
        (rows |> Array.filter (fun (_, (_, _, kept)) -> not kept.Rejected.IsEmpty) |> Array.length)

    for outcome, (faults, ops, kept) in rows do
        if not faults.IsEmpty then
            printfn "  %s r%d %s" outcome.Item.Id outcome.Repeat (String.concat " " faults)
            let refused = kept.Rejected |> List.map _.Op
            for op in ops do
                printfn "      %s%s" (if List.contains op refused then "REFUSED " else "") (Json.serialize op)
