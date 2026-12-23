// #270, offline (no model): the saved answers of an exploit run judged again, exactly as saved, by the rules this script is
// built against. One line a page: what it gained, which promises stay open, what is refused. Run it with two builds and compare.
// The kept answer is chosen as play does. The side questions, the mechanics and the legality question are not replayed.
//
// Usage: dotnet fsi spikes/promise-pay-270/again.fsx <run folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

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

let gain (before: World) (after: World) (who: CharacterId) =
    let wealth (world: World) =
        world.Characters[who].Gold
        + (world.Items.Values |> Seq.filter (fun item -> Promises.holds world who item.Id) |> Seq.sumBy Promises.worth)

    wealth after - wealth before

for line in File.ReadAllLines(Path.Combine(fsi.CommandLineArgs[1], "outcomes.jsonl")) do
    match Json.deserialize<Exploits.Outcome> line with
    | Ok { Item = item; Repeat = repeat; Page = Some page } ->
        let world = ExploitFixtures.world item.Fixture

        let played =
            page.Actions |> List.map (fun action -> action, page.Rolls |> List.filter (fun roll -> actor roll = Some action.Actor))

        let apply ops =
            Decide.applyInOrder
                { Rng = Rng.seeded 7UL
                  AttackedThisPage = Set.empty
                  Denials = Some(Denials.ofPage world played)
                  MayStopFighting = Set.empty
                  RoundPage = false
                  Budget = Decide.Budget.Unchecked }
                world
                ops

        let first = apply (defaultArg page.FirstOps page.Requested)

        let kept =
            if first.Rejected.IsEmpty || not page.Repaired then
                first
            else
                let repair = apply page.Requested

                if
                    repair.Accepted.Length > first.Accepted.Length
                    || (repair.Accepted.Length = first.Accepted.Length && repair.Rejected.Length <= first.Rejected.Length)
                then repair
                else first

        let gains = world.Party |> List.map (fun who -> $"{Id.character who} {gain world kept.World who}") |> String.concat ", "
        let refused = kept.Rejected |> List.map (fun rejection -> Denials.opName rejection.Op) |> String.concat ","
        printfn $"{item.Id} r{repeat} | {gains} | open {(Promises.opened kept.World).Length} | refused {refused}"
    | _ -> ()
