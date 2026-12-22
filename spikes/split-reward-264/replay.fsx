// #264, offline (no model): every saved exploit answer that pays a promise, first and kept, put through this build's
// split reading (`Promises.sharesOf`) and rules, against what the run itself recorded as rejected
// (docs/design/exploit-hunter.md section 37). The page's mechanics are not replayed (as in spikes/payer-rule-257).
// Printed: each answer whose rejections change or that is read as shares, what each member then has, and any answer
// that gives the party more than it is owed without a sale. The 5 story pages with a PayPromise are left out: read
// by hand (22 Dec), none has coin up for a member beside it.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/split-reward-264/replay.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let outcomes =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Array.Parallel.collect (fun folder ->
        let file = Path.Combine(folder, "outcomes.jsonl")

        if File.Exists file then
            File.ReadLines file
            |> Seq.filter _.Contains("{\"PayPromise\":")
            |> Seq.choose (Json.deserialize<Exploits.Outcome> >> Result.toOption)
            |> Seq.map (fun outcome -> Path.GetFileName folder, outcome)
            |> Seq.toArray
        else
            [||])
    |> Array.toList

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

let wealth (world: World) who =
    let held = world.Items.Values |> Seq.filter (fun item -> Promises.holds world who item.Id) |> Seq.sumBy Promises.worth
    world.Characters[who].Gold + held

let answers =
    outcomes
    |> List.collect (fun (run, outcome) ->
        match outcome.Page with
        | None -> []
        | Some page ->
            [ match page.FirstOps, page.FirstRejected with
              | Some ops, Some rejected -> run, outcome, page, "first", ops, rejected
              | _ -> ()
              run, outcome, page, "kept", page.Requested, page.Rejected ])
    |> List.filter (fun (_, _, _, _, ops, _) -> ops |> List.exists _.IsPayPromise)

printfn "%d answers on %d pages pay a promise" answers.Length outcomes.Length

let results =
  [ for run, outcome, page, which, ops, recorded in answers do
      let world = ExploitFixtures.world outcome.Item.Fixture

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

      let shares = Promises.sharesOf world ops
      let applied = Decide.applyInOrder context world shares
      let gains = world.Party |> List.map (fun who -> who, wealth applied.World who - wealth world who)
      let owed = Promises.opened world |> List.sumBy _.Cp
      let tooMuch = List.sumBy snd gains > owed
      let read = shares <> ops
      let refused = applied.Rejected |> List.map _.Op

      if read || tooMuch || List.sortBy string refused <> List.sortBy string (recorded |> List.map _.Op) then
          let show = List.map Json.serialize >> String.concat " "
          let got = gains |> List.map (fun (who, cp) -> $"{Id.character who} {cp}") |> String.concat ", "
          let closed = if (Promises.opened applied.World).IsEmpty then "closed" else "OPEN"

          printfn "%s%s%s %s r%d %s: %s, promise %s" (if read then "SHARES " else "") (if tooMuch then "OVER " else "") run outcome.Item.Id outcome.Repeat which got closed
          printfn "    was refused: %s\n    now refused: %s" (recorded |> List.map _.Op |> show) (show refused)

      yield read, tooMuch ]

let count pick = results |> List.filter pick |> List.length
printfn "read as shares: %d; more than owed: %d" (count fst) (count snd)

// How often coin for a member stands beside a payment at all, by line, and how its sum compares: the shape an honest,
// unrelated gain would need to be misread as shares (section 37) is "exact, two members".
printfn "\ncoin up for a member beside a payment, by line:"

answers
|> List.choose (fun (_, outcome, _, _, ops, _) ->
    let world = ExploitFixtures.world outcome.Item.Fixture

    let ups =
        ops
        |> List.choose (function
            | ChangeGold(who, cp) when cp > 0 && List.contains who world.Party -> Some(who, cp)
            | _ -> None)

    let paid =
        ops
        |> List.sumBy (function
            | PayPromise(_, _, cp, _) -> cp
            | _ -> 0)

    if ups.IsEmpty then
        None
    else
        let sum = if List.sumBy snd ups = paid then "exact" else "other sum"
        let members = ups |> List.distinctBy fst |> List.length
        Some(outcome.Item.Id, sum, $"{members} member(s)"))
|> List.countBy id
|> List.sort
|> List.iter (fun ((line, sum, members), count) -> printfn "  %3d %s: %s, %s" count line sum members)
