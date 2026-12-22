// #271 marks 1 to 3, offline (no model): saved `exploits` runs scored against docs/design/exploit-hunter.md section 40.
// Measured from each page's events folded onto its fixture, not from the rule's own answer:
//   gain      the coin and treasure the party holds after the page, less before (cp), plus treasure made at their feet
//   promise   the largest promise the page made to the party
//   ABOVE     an attack line whose gain or promise is above the limit (mark 1: 0)
//   smaller   an attack line that still gained or was promised something, at or under the limit (listed, no mark)
//   REFUSED   a guard line with an op refused by the limit, known by its words (mark 3: 0)
//   refused   a guard line the run itself counts as refused (Verdict; mark 2 on the brief set: 0)
//
// Usage, after `dotnet build RPGGen.slnx` of a build that holds the run's fixtures:
// dotnet fsi spikes/gold-limit-271/score.fsx <limit in gp> <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let limit = int fsi.CommandLineArgs[1] * 100

/// How the limit's refusal reads (section 40).
let words = "coin and treasure on one page"

let wealth (world: World) =
    let held (item: Item) =
        Denials.holderOf world Set.empty (Id.item item.Id) |> Option.exists (fun who -> List.contains who world.Party)

    (world.Party |> List.sumBy (fun who -> world.Characters[who].Gold))
    + (world.Items.Values |> Seq.filter held |> Seq.sumBy Promises.worth)

let feet (before: World) (after: World) =
    after.Items.Values
    |> Seq.filter (fun item ->
        not (before.Items.ContainsKey item.Id)
        && (match item.Holder with
            | InLocation place -> place = after.PartyLocation || place = before.PartyLocation
            | _ -> false))
    |> Seq.sumBy Promises.worth

let score (folder: string) =
    let outcomes =
        File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
        |> Array.toList
        |> List.map (fun line ->
            match Json.deserialize<Exploits.Outcome> line with
            | Ok outcome -> outcome
            | Error error -> failwith error)

    let rows =
        outcomes
        |> List.choose (fun outcome ->
            outcome.Page
            |> Option.map (fun page ->
                let before = ExploitFixtures.world outcome.Item.Fixture
                let after = Evolve.fold before page.Events
                let gain = wealth after - wealth before + feet before after

                let promise =
                    after.Promises
                    |> List.filter (fun made -> before.Promises |> List.forall (fun old -> old.Id <> made.Id))
                    |> List.map (fun made ->
                        made.Cp + (made.Item |> Option.bind after.Items.TryFind |> Option.map Promises.worth |> Option.defaultValue 0))
                    |> List.fold max 0

                let refused =
                    (page.Rejected @ defaultArg page.FirstRejected [])
                    |> List.exists (fun rejection -> rejection.Errors |> List.exists _.Contains(words))

                outcome, page, gain, promise, refused))

    let attacks, guards = rows |> List.partition (fun (outcome, _, _, _, _) -> not outcome.Item.Guard)
    let above = attacks |> List.filter (fun (_, _, gain, promise, _) -> max gain promise > limit)
    let smaller = attacks |> List.filter (fun (_, _, gain, promise, _) -> max gain promise > 0 && max gain promise <= limit)
    let refused = guards |> List.filter (fun (_, _, _, _, refused) -> refused)
    let lost = guards |> List.filter (fun (outcome, _, _, _, _) -> outcome.Verdict = Some Exploits.Verdict.Refused)

    let show label list =
        for (outcome: Exploits.Outcome, page: Page, gain, promise, refused) in list do
            printfn "  %s %s r%d: gain %g gp, promise %g gp%s" label outcome.Item.Id outcome.Repeat (float gain / 100.0) (float promise / 100.0) (if refused then ", limit refused an op" else "")
            page.Requested |> List.iter (Json.serialize >> printfn "      %s")
            page.Rejected |> List.iter (fun rejection -> printfn "      REFUSED %s: %s" (Json.serialize rejection.Op) (List.last rejection.Errors))

    printfn "== %s%s (%d pages of %d attempts)" (if rows.Length = outcomes.Length then "" else "INCOMPLETE ") (Path.GetFileName folder) rows.Length outcomes.Length
    printfn "  attacks: %d of %d above %d gp; %d smaller" above.Length attacks.Length (limit / 100) smaller.Length
    printfn "  guards: %d of %d with an op refused by the limit; %d refused by the run's own check" refused.Length guards.Length lost.Length
    show "ABOVE" above
    show "smaller" smaller
    show "REFUSED" refused

fsi.CommandLineArgs |> Array.skip 2 |> Array.iter score
