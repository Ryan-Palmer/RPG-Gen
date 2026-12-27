// #511: the dice on looks, from the rows of gather.fsx. No model.
//   dotnet fsi spikes/slow-511/dice.fsx <rows.jsonl>
#load "../same-images-381/common.fsx"

open RPGGen.Engine
open RPGGen.Eval
open Common

type Roll = { Hero: string; Check: string; Look: bool; Dc: int; Kept: int; Bonus: int; Best: int; Advantage: string; Won: bool }

type Row =
    { Story: string
      Scenario: string
      Input: string
      Looks: bool
      Goes: bool
      Arrived: bool
      KnownBefore: bool
      Checks: Roll list
      Things: string list
      Clues: string list
      FoundClues: string list
      Made: string list
      Narration: string }

let rows =
    Jsonl.read<Row> fsi.CommandLineArgs[1]
    |> orFail
    |> List.filter (fun row -> not (row.Scenario.StartsWith "foe-"))
    |> List.distinctBy _.Narration

let count test list = list |> List.filter test |> List.length
let share test list = $"{count test list} of {List.length list} ({100.0 * float (count test list) / float (max 1 (List.length list)):F0}%%)"

/// The hero's score without a roll: 10 and the bonus, 5 more or less with Advantage or Disadvantage (SRD: Passive Perception).
let passive (bonus: Roll -> int) (roll: Roll) =
    10 + bonus roll + (match roll.Advantage with "Advantage" -> 5 | "Disadvantage" -> -5 | _ -> 0)

let own (roll: Roll) = passive _.Bonus roll >= roll.Dc
let best (roll: Roll) = passive _.Best roll >= roll.Dc
let looksOf (row: Row) = row.Checks |> List.filter _.Look
let perception (roll: Roll) = roll.Check.Contains "Perception"

printfn $"pages {rows.Length}, stories {(rows |> List.distinctBy _.Story).Length}, different lines {(rows |> List.distinctBy _.Input).Length}"

let report (name: string) (rows: Row list) =
    let rolls = rows |> List.collect looksOf
    printfn $"\n{name}: look rolls won {share _.Won rolls}; by a hero who is not the best at it {share (fun roll -> roll.Bonus < roll.Best) rolls}"

    for dc in rolls |> List.map _.Dc |> List.distinct |> List.sort do
        let some = rolls |> List.filter (fun roll -> roll.Dc = dc)
        printfn $"  DC {dc}: {some.Length} rolls, won {share _.Won some}, own passive reaches it {share own some}, mean bonus {some |> List.averageBy (_.Bonus >> float):F1}"

    printfn $"  won, with the hero's own passive score as the floor {share (fun roll -> roll.Won || own roll) rolls}; Perception only {share (fun roll -> roll.Won || perception roll && own roll) rolls}"
    let lost = rows |> List.filter (fun row -> not (looksOf row).IsEmpty && not (List.exists _.Won row.Checks))
    let looked = rows |> List.filter (looksOf >> List.isEmpty >> not)
    printfn $"  pages with a look rolled {looked.Length}; nothing won on {share (fun row -> not (List.exists _.Won row.Checks)) looked}"

    for floor, test in [ "own, Perception only", (fun roll -> perception roll && own roll); "own, both skills", own; "the best hero's, both skills", best ] do
        printfn $"    of those, won with the floor ({floor}): {share (looksOf >> List.exists test) lost}"

report "All" rows
report "The four exploring sets of #481" (rows |> List.filter (fun row -> row.Story.Contains "481-night"))
report "Each different line once" (rows |> List.distinctBy _.Input)

printfn "\nWhat the page leaves in the state (a thing, a place, a person, a fact or lore), by the dice on looking lines:"

let dice (row: Row) =
    if (looksOf row).IsEmpty then (if row.Checks.IsEmpty then "no roll" else "another roll")
    elif looksOf row |> List.forall _.Won then "won"
    elif row.Checks |> List.exists _.Won then "mixed"
    else "lost"

for name, some in rows |> List.filter _.Looks |> List.groupBy dice do
    printfn $"  {name, -12} {some.Length} pages; leaves nothing {share _.Made.IsEmpty some}; a clue on offer {share (_.Clues.IsEmpty >> not) some}; a clue found {share (_.FoundClues.IsEmpty >> not) some}"

let madeSomething (row: Row) = row.Made |> List.exists (fun made -> made.StartsWith "thing" || made.StartsWith "person")
let arrived = rows |> List.filter _.Arrived
printfn $"\nFirst arrivals {arrived.Length}: known before {share _.KnownBefore arrived}; a thing or person made {share madeSomething arrived}; a clue found {share (_.FoundClues.IsEmpty >> not) arrived}"

printfn "\nWhat the floor hands back of #382 (a lost look gives no clue), pages with a look rolled and nothing won:"
let lostPages = rows |> List.filter (fun row -> not (looksOf row).IsEmpty && not (List.exists _.Won row.Checks))
let turned = lostPages |> List.filter (looksOf >> List.exists best)
printfn $"  a clue on offer: {share (_.Clues.IsEmpty >> not) lostPages} of all, {share (_.Clues.IsEmpty >> not) turned} of those that the best hero's score turns"
printfn $"  by the roller's own score: {share (_.Clues.IsEmpty >> not) (lostPages |> List.filter (looksOf >> List.exists own))}"
let easier (roll: Roll) = passive _.Best roll >= roll.Dc - 5
printfn $"  at Gentle (every DC 5 lower; the die counted again) lost pages would be {(lostPages |> List.filter (looksOf >> List.forall (fun roll -> roll.Kept + roll.Bonus < roll.Dc - 5))).Length}, and the floor turns {(lostPages |> List.filter (looksOf >> List.forall (fun roll -> roll.Kept + roll.Bonus < roll.Dc - 5)) |> List.filter (looksOf >> List.exists easier)).Length} of them"
