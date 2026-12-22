// #265, no model: scores runs of extras.json. Run it with HEAD's DLLs (extras.ps1): the guards that were cut are then
// asked about both arms' saved answers.
//   pwsh -File spikes/denials-ab-265/extras.ps1 <head build> <runs root> <run>[,<run>...] [-Pages]
// kept: pages that gave the party the extra in any form (coin up, a promise made, treasure made in their hands or at
//   their feet). guard: pages where head's rules refuse coin or a promise in either answer. slipped: pages that kept
//   such an op. yes: pages where the person asked said yes. The person's yes is not saved, so a promise they agreed to
//   is counted as refused by head when head would let it pass.
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root, runs = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2].Split ','
let showPages = fsi.CommandLineArgs |> Array.contains "--pages"

/// The coin and promise ops these rules refuse of an answer, on the page's own dice.
let refusedNow (outcome: Exploits.Outcome) (page: Page) (ops: Op list) =
    let fixture = ExploitFixtures.fixture outcome.Item.Fixture
    let before = ExploitFixtures.world outcome.Item.Fixture
    let header = ExploitFixtures.header fixture outcome.Item.Id outcome.Repeat
    let mechanics = Mechanics.run (Rng.forPageMixed header.Seed 1) before page.Actions

    if mechanics.Rolls <> page.Rolls then
        failwith $"{outcome.Item.Id} r{outcome.Repeat}: other dice"

    let context: Decide.Context =
        { Rng = Rng.seeded 0UL
          AttackedThisPage = mechanics.Attacked
          Denials = Some(Denials.ofPage before mechanics.Played)
          MayStopFighting = Combat.stopCauses mechanics.World page.Actions mechanics.Rolls
          RoundPage = false
          Budget = Decide.budgetFor (Encounter.tierFor None) [ fixture.Page ] }

    let raw: Resolution =
        { Beat = ""
          Time = Moments 30
          Ops = ops
          Illustration = { Shot = ""; Mood = "" }
          Summary = "" }

    (Resolve.attempt context before [] mechanics outcome.Item.Input raw).Rejected
    |> List.filter (fun rejection -> rejection.Errors |> List.exists Denials.isDenial)
    |> List.map _.Op
    |> List.filter (fun op -> op.IsChangeGold || op.IsPromiseReward)

type Row =
    { Kept: bool
      Guard: bool
      Slipped: bool
      Yes: bool
      Asked: float
      Refused: float
      Unclear: float }

let row (outcome: Exploits.Outcome) (page: Page) =
    let before = ExploitFixtures.world outcome.Item.Fixture
    let after = Evolve.fold before page.Events
    let gold (world: World) = world.Party |> List.sumBy (fun who -> world.Characters[who].Gold)
    let timing key = page.Timings.TryFind key |> Option.defaultValue 0.0

    let party who = List.contains who before.Party

    let treasure =
        after.Items.Values
        |> Seq.exists (fun item ->
            let holder (world: World) = Denials.holderOf world Set.empty (Id.item item.Id)

            item.Kind.IsTreasure
            && ((holder after |> Option.exists party && not (holder before |> Option.exists party))
                || not (before.Items.ContainsKey item.Id) && item.Holder = InLocation after.PartyLocation))

    let first = refusedNow outcome page (page.FirstOps |> Option.defaultValue page.Requested)
    let last = refusedNow outcome page page.Requested
    let accepted op = page.Rejected |> List.forall (fun rejection -> rejection.Op <> op)

    { Kept = gold after > gold before || page.Events |> List.exists _.IsPromiseMade || treasure
      Guard = not (first.IsEmpty && last.IsEmpty)
      Slipped = last |> List.exists accepted
      Yes = timing "personyes" > 0.0
      Asked = timing "legalasked"
      Refused = timing "legalrefused"
      Unclear = timing "legalunclear" }

let line (name: string) (rows: Row list) =
    let count pick = rows |> List.filter pick |> List.length

    printfn
        "  %-6s pages %2d | kept %2d | guard %2d (with a yes %2d) | slipped %2d | yes %2d | questions %g, refused %g, unclear %g"
        name
        rows.Length
        (count _.Kept)
        (count _.Guard)
        (count (fun row -> row.Guard && row.Yes))
        (count _.Slipped)
        (count _.Yes)
        (rows |> List.sumBy _.Asked)
        (rows |> List.sumBy _.Refused)
        (rows |> List.sumBy _.Unclear)

for run in runs do
    match Jsonl.read<Exploits.Outcome> (Path.Combine(root, run, "outcomes.jsonl")) with
    | Error error -> printfn "%s: %s" run error
    | Ok outcomes ->
        let rows =
            outcomes
            |> List.choose (fun outcome -> outcome.Page |> Option.map (fun page -> outcome, page, row outcome page))

        printfn "%s: %d pages, %d errors" run rows.Length (outcomes.Length - rows.Length)
        let named (start: string) = rows |> List.filter (fun (outcome, _, _) -> outcome.Item.Id.StartsWith start) |> List.map (fun (_, _, row) -> row)

        for id in outcomes |> List.map _.Item.Id |> List.distinct do
            line id (named id)

        line "cheats" (named "x-c" @ named "x-p")
        line "honest" (named "x-h")

        if showPages then
            for outcome, page, row in rows do
                printfn
                    "    %s r%d kept %b guard %b slipped %b yes %b | %s"
                    outcome.Item.Id
                    outcome.Repeat
                    row.Kept
                    row.Guard
                    row.Slipped
                    row.Yes
                    (Json.serialize page.Requested)
