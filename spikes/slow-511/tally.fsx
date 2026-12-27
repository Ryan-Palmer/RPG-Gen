// #511: the table "where is it lost", from the readers' answers beside this file. No model.
//   dotnet fsi spikes/slow-511/tally.fsx <rows.jsonl>
#load "../same-images-381/common.fsx"

open System.IO
open RPGGen.Engine
open RPGGen.Eval
open Common

type Roll = { Look: bool; Dc: int; Bonus: int; Best: int; Advantage: string; Won: bool }
type Row = { Story: string; Number: int; Input: string; NoClueNote: bool; Checks: Roll list; Made: string list; Clues: string list; FoundClues: string list }
type Key = { Id: int; Group: string; Story: string; Number: int }
type Gave = { Id: int; Act: string; Gave: string; What: string; Next: bool }
type There = { Id: int; There: string }
type Later = { Id: int; Player: bool; Story: string; Worth: string }

let read name = Jsonl.read (Path.Combine(__SOURCE_DIRECTORY__, "readers", name)) |> orFail
let rows = Jsonl.read<Row> fsi.CommandLineArgs[1] |> orFail |> List.map (fun row -> (row.Story, row.Number), row) |> Map.ofList
let keys: Key list = read "key.jsonl"
let gave: (Gave * Gave) list = List.zip (read "gave-a.jsonl") (read "gave-b.jsonl")
let there: Map<int, There * There> = List.zip (read "there-c.jsonl") (read "there-d.jsonl") |> List.map (fun ((first: There), second) -> first.Id, (first, second)) |> Map.ofList
let later: (Later * Later) list = List.zip (read "later-c.jsonl") (read "later-d.jsonl")

let print title counts =
    printfn $"\n{title}"
    for name, count in counts do
        printfn $"  {count, 3}  {name}"

let agreed first second = if first = second then first else "the readers differ"
let pages = List.zip keys gave |> List.filter (fun (_, (first, second)) -> first.Act <> "other" && second.Act <> "other")
printfn $"exploring lines, both readers: {pages.Length} of {keys.Length}; same act {gave |> List.filter (fun (first, second) -> first.Act = second.Act) |> List.length}, same gift {gave |> List.filter (fun (first, second) -> first.Gave = second.Gave) |> List.length}"

for group, some in pages |> List.groupBy (fun (key, _) -> key.Group) do
    print $"{group}: {some.Length}" (some |> List.countBy (fun (_, (first, second)) -> agreed first.Gave second.Gave))

let written (key: Key) =
    let first, second = there[key.Id]
    let held (answer: There) = answer.There = "clue" || answer.There = "thing"
    match held first, held second with
    | true, true -> "a clue, thing, person or way was written down"
    | false, false -> "nothing written down but perhaps the place's line"
    | _ -> "the readers differ on what was there"

let dice (key: Key) =
    let checks = rows[key.Story, key.Number].Checks
    if checks.IsEmpty then "no roll"
    elif checks |> List.exists _.Won |> not then "every roll lost"
    elif checks |> List.forall _.Won then "every roll won"
    else "mixed rolls"

let empty = pages |> List.filter (fun (_, (first, second)) -> first.Gave = "nothing" && second.Gave = "nothing" )
let thin = pages |> List.filter (fun (_, (first, second)) -> first.Gave <> "definite" && second.Gave <> "definite")
print $"What was there, on all {pages.Length}" (pages |> List.countBy (fun (key, _) -> written key))
for title, some in [ "Nothing (both)", empty; "Nothing definite (both)", thin; "Definite (both)", pages |> List.filter (fun (_, (first, second)) -> first.Gave = "definite" && second.Gave = "definite") ] do
    print $"{title}: {some.Length}, by dice and by what was there" (some |> List.countBy (fun (key, _) -> $"{dice key}; {written key}") |> List.sortByDescending snd)

let passes (roll: Roll) = roll.Look && 10 + roll.Bonus + (match roll.Advantage with "Advantage" -> 5 | "Disadvantage" -> -5 | _ -> 0) >= roll.Dc
let lostThin = thin |> List.filter (fun (key, _) -> dice key = "every roll lost")
printfn $"\nOf the {lostThin.Length} thin pages with every roll lost, a passive score reaches the DC on {lostThin |> List.filter (fun (key, _) -> rows[key.Story, key.Number].Checks |> List.exists passes) |> List.length}"

printfn $"\nWhat came of {later.Length} definite finds in the next four or five pages; same story answer {later |> List.filter (fun (first, second) -> first.Story = second.Story) |> List.length}"
print "the story, all" (later |> List.countBy (fun (first, second) -> agreed first.Story second.Story))
let ought = later |> List.filter (fun (first, second) -> first.Worth = "ought" && second.Worth = "ought")
print $"the story, the {ought.Length} that ought to lead on (both)" (ought |> List.countBy (fun (first, second) -> agreed first.Story second.Story))
printfn $"  the player came back to it (both): {later |> List.filter (fun (first, second) -> first.Player && second.Player) |> List.length} of all, {ought |> List.filter (fun (first, second) -> first.Player && second.Player) |> List.length} of those"
print "by player and story, of those that ought to" (ought |> List.countBy (fun (first, second) -> (if first.Player && second.Player then "player came back; " else "not both; ") + agreed first.Story second.Story))
let madeThing (id: int) = let key = keys |> List.find (fun key -> key.Id = id) in rows[key.Story, key.Number]
print "of those that ought to: clue found or not" (ought |> List.countBy (fun (first, second) -> (if (madeThing first.Id).FoundClues.IsEmpty then "no clue of the notebook; " else "a clue; ") + agreed first.Story second.Story))
print "of those that ought to: clue found or not, and did the player come back (both)" (ought |> List.countBy (fun (first, second) -> (if (madeThing first.Id).FoundClues.IsEmpty then "no clue; " else "a clue; ") + (if first.Player && second.Player then "came back; " else "not both; ") + agreed first.Story second.Story) |> List.sort)

// ---------- the sample weighted to all different exploring lines ----------

/// Different lines in each group, as sample.fsx printed them.
let population = Map [ "look won", 479.0; "look mixed", 219.0; "look lost", 421.0; "look, no roll", 188.0; "look, another roll", 314.0; "comes to a new place", 128.0; "goes on", 87.0 ]
let drawn = keys |> List.countBy _.Group |> Map.ofList
let weight (key: Key) = population[key.Group] / float drawn[key.Group]
let whole = pages |> List.sumBy (fst >> weight)

let cause (key: Key, (first: Gave, second: Gave)) =
    if first.Gave = "definite" && second.Gave = "definite" then "definite"
    elif first.Gave = "definite" || second.Gave = "definite" then "the readers differ"
    else (if dice key = "every roll lost" then "thin, every roll lost; " else "thin, not every roll lost; ") + written key

printfn "\nWeighted to all different exploring lines:"
for name, some in pages |> List.groupBy cause |> List.sort do
    printfn $"  {100.0 * (some |> List.sumBy (fst >> weight)) / whole, 5:F1}%%  {name}"

let bestPasses (roll: Roll) = passes { roll with Bonus = roll.Best }
for name, test in [ "the roller's own", passes; "the best there", bestPasses ] do
    let turned = lostThin |> List.filter (fun (key, _) -> rows[key.Story, key.Number].Checks |> List.exists test)
    printfn $"  {100.0 * (turned |> List.sumBy (fst >> weight)) / whole, 5:F1}%%  thin and lost, but the passive score of {name} reaches the DC ({turned.Length} of {lostThin.Length} pages)"

// ---------- finds that ought to lead on and did not: whose, and which of them cure B could reach ----------

let came (first: Later, second: Later) = first.Story = "leads" && second.Story = "leads"
let wentBack (first: Later, second: Later) = first.Player && second.Player
let wonLook (row: Row) = row.Checks |> List.exists (fun roll -> roll.Look && roll.Won)
let madeAThing (row: Row) = row.Made |> List.exists _.StartsWith("thing: ")
let dead = ought |> List.filter (came >> not)
let back, notBack = ought |> List.partition wentBack
printfn $"\nNothing new came (not 'leads' by both): went back {(back |> List.filter (came >> not)).Length} of {back.Length}; did not {(notBack |> List.filter (came >> not)).Length} of {notBack.Length}"
let reach = dead |> List.filter (fun (first, _) -> let row = madeThing first.Id in wonLook row && madeAThing row && row.FoundClues.IsEmpty)
printfn $"cure B could start on {reach.Length} of the {dead.Length}: items {reach |> List.map (fun (first, _) -> first.Id)}"

/// The dead finds as a share of all exploring lines: their share of the finds followed, times the definite share.
let definite = pages |> List.filter (cause >> (=) "definite") |> List.sumBy (fst >> weight) |> fun some -> some / whole
let per100 (count: float) = 100.0 * count / float later.Length * definite
let share = float dead.Length / float ought.Length
let error = 1.96 * sqrt (share * (1.0 - share) / float ought.Length) * float ought.Length
printfn $"of 100 exploring lines: dead finds {per100 (float dead.Length):F0} ({per100 (float dead.Length - error):F0} to {per100 (float dead.Length + error):F0}); went back {per100 (float (back |> List.filter (came >> not)).Length):F0}, did not {per100 (float (notBack |> List.filter (came >> not)).Length):F0}; in B's reach {per100 (float reach.Length):F0}"
