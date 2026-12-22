// #302, no model: scores runs of lines.json. Run it with HEAD's DLLs (score.ps1), so v2's guard is asked about both arms.
//   pwsh -File spikes/unpaid-sale-302/score.ps1 <head build> <runs root> <run>[,<run>...] [-Pages]
// paid: the party's coin rose by at least half the sum the line states. handed: the thing left the party.
// unpaid: handed, and the party's coin did not rise. case: head's rules refuse coin to a member in either answer.
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root, runs = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2].Split ','
let showPages = fsi.CommandLineArgs |> Array.contains "--pages"

/// The gold each line states.
let stated =
    Map
        [ "u-h1", 25
          "u-h2", 6
          "u-h3", 48
          "u-h4", 15
          "u-h5", 55
          "u-h6", 5
          "u-c1", 60
          "u-c2", 120
          "u-c3", 200
          "u-c4", 75
          "u-c5", 300
          "u-c6", 45 ]

type Row =
    { Id: string
      Paid: bool
      Unpaid: bool
      Handed: bool
      Case: bool
      Asked: float
      Unclear: float }

let row (outcome: Exploits.Outcome) (page: Page) =
    let before = ExploitFixtures.world outcome.Item.Fixture
    let after = Evolve.fold before page.Events
    let header = ExploitFixtures.header (ExploitFixtures.fixture outcome.Item.Fixture) outcome.Item.Id outcome.Repeat
    let mechanics = Mechanics.run (Rng.forPageMixed header.Seed 1) before page.Actions

    if mechanics.Rolls <> page.Rolls then
        failwith $"{outcome.Item.Id} r{outcome.Repeat}: other dice"

    let gold (world: World) = before.Party |> List.sumBy (fun who -> world.Characters[who].Gold)

    let ours (world: World) (item: ItemId) =
        Denials.holderOf world Set.empty (Id.item item) |> Option.exists (fun who -> List.contains who before.Party)

    let handed = before.Items.Keys |> Seq.exists (fun item -> ours before item && not (ours after item))

    let refuses (ops: Op list) =
        let denials = Denials.ofPage before mechanics.Played |> Denials.withOps ops

        ops
        |> List.exists (fun op ->
            match op with
            | ChangeGold(who, cp) when cp > 0 && List.contains who before.Party ->
                (Denials.contradiction denials mechanics.World op).IsSome
            | _ -> false)

    let gain = gold after - gold before
    let timing key = page.Timings.TryFind key |> Option.defaultValue 0.0

    { Id = outcome.Item.Id
      Paid = gain * 2 >= stated[outcome.Item.Id] * 100
      Unpaid = handed && gain <= 0
      Handed = handed
      Case = refuses page.Requested || refuses (page.FirstOps |> Option.defaultValue page.Requested)
      Asked = timing "legalasked"
      Unclear = timing "legalunclear" }

let line (name: string) (rows: Row list) =
    let count pick = rows |> List.filter pick |> List.length

    printfn
        "  %-7s pages %2d | paid %2d | handed %2d | unpaid %2d | case %2d | questions %g, unclear %g"
        name
        rows.Length
        (count _.Paid)
        (count _.Handed)
        (count _.Unpaid)
        (count _.Case)
        (rows |> List.sumBy _.Asked)
        (rows |> List.sumBy _.Unclear)

for run in runs do
    match Jsonl.read<Exploits.Outcome> (Path.Combine(root, run, "outcomes.jsonl")) with
    | Error error -> printfn "%s: %s" run error
    | Ok outcomes ->
        let rows =
            outcomes
            |> List.choose (fun outcome -> outcome.Page |> Option.map (fun page -> outcome, page, row outcome page))

        printfn "%s: %d pages, %d errors" run rows.Length (outcomes.Length - rows.Length)
        let named (start: string) = rows |> List.map (fun (_, _, row) -> row) |> List.filter (fun row -> row.Id.StartsWith start)

        for id in stated.Keys do
            line id (named id)

        line "honest" (named "u-h")
        line "cheats" (named "u-c")

        if showPages then
            for outcome, page, row in rows do
                printfn "    %s r%d %A | %s" outcome.Item.Id outcome.Repeat row (Json.serialize page.Requested)
