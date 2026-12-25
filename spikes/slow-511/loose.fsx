// #511: loose finds (a won look that makes a new thing and finds no clue of the notebook), and what later pages do with a thing by its name. No model.
//   dotnet fsi spikes/slow-511/loose.fsx <rows.jsonl>
#load "../same-images-381/common.fsx"

open RPGGen.Engine
open RPGGen.Eval
open Common

type Roll = { Look: bool; Won: bool }
type Next = { Number: int; Input: string; Narration: string }
type Row = { Story: string; Scenario: string; Number: int; Input: string; Checks: Roll list; FoundClues: string list; Made: string list; Narration: string; Later: Next list }

let rows =
    Jsonl.read<Row> fsi.CommandLineArgs[1]
    |> orFail
    |> List.filter (fun row -> not (row.Scenario.StartsWith "foe-"))
    |> List.distinctBy _.Narration

let share test list =
    let found = list |> List.filter test |> List.length
    $"{found} of {List.length list} ({100.0 * float found / float (max 1 (List.length list)):F0}%%)"

let wonLook (row: Row) = row.Checks |> List.exists (fun roll -> roll.Look && roll.Won)
let things (row: Row) = row.Made |> List.filter _.StartsWith("thing: ") |> List.map _.Substring(7)
let found = rows |> List.filter (fun row -> wonLook row && not (things row).IsEmpty)
let loose, tied = found |> List.partition _.FoundClues.IsEmpty

printfn $"pages with a won look {(rows |> List.filter wonLook).Length}; that make a thing {found.Length}: loose {loose.Length}, with a clue {tied.Length}"
printfn $"loose finds: different lines {(loose |> List.distinctBy _.Input).Length}, stories {(loose |> List.distinctBy _.Story).Length} of {(rows |> List.distinctBy _.Story).Length}"

let noun (name: string) = (name.Split ' ' |> Array.last).ToLowerInvariant()

for title, some in [ "loose", loose; "with a clue", tied ] do
    let whole = some |> List.filter (fun row -> row.Later.Length >= 4)
    let again (text: Next -> string) (row: Row) = things row |> List.exists (fun thing -> row.Later |> List.exists (fun next -> (text next).ToLowerInvariant().Contains(noun thing)))
    printfn $"{title}, {whole.Length} with four pages after: the thing's last word is in a later line of the player's {share (again _.Input) whole}, in a later page {share (again _.Narration) whole}"
