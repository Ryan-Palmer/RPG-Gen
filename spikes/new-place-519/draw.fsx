// #519: pages for two blind readers: where does the page show the new thing? No model.
//   dotnet fsi spikes/new-place-519/draw.fsx <out.jsonl of count.fsx> <folder> [<key.jsonl of the set already read>]
// With a key: the blind set, 40 pages the rule turns and 10 it leaves, none of them in that key.
// Writes sheet.md (what a reader sees) and key.jsonl (the group of each item). One thing a page, one page for each script,
// page number and thing; the newest runs first in each group.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Eval
open RPGGen.Engine

type Row =
    { Run: string; Story: string; Page: int; Moved: bool; Fresh: bool; Thing: string; Said: string; BeforeMove: bool; Stored: string
      Left: string; Came: string; StoredAt: string; Input: string; LastPage: string; Beat: string; Narration: string; Ops: string list }

type Key = { Item: int; Group: string; Row: Row }

let rows = Jsonl.read<Row> fsi.CommandLineArgs[1] |> Result.defaultWith failwith
let folder = fsi.CommandLineArgs[2]

let read: Key list =
    if fsi.CommandLineArgs.Length > 3 then Jsonl.read fsi.CommandLineArgs[3] |> Result.defaultWith failwith else []

let likeness row = (row.Story.Split '/')[0], row.Page, row.Thing.ToLowerInvariant()
let seen = read |> List.map (_.Row >> likeness) |> Set.ofList

let blindGroupOf row =
    match row.Fresh, row.Said, row.BeforeMove, row.Stored with
    | _, _, _, "" -> None
    | true, ("the place they left" | "another place"), false, _ -> Some("Rule: after the move, an older place by its id", 40)
    | _, "here", true, _ -> Some("Left alone: 'here' before the move", 10)
    | _ -> None

let groupOf row =
    match row.Fresh, row.Said, row.BeforeMove, row.Stored with
    | _, _, _, "" -> None
    | true, "here", true, _ -> Some("A new place, 'here' before the move", 15)
    | true, "here", false, "with them" -> Some("G new place, 'here' after the move (stored with them)", 12)
    | true, "the place they left", _, _ -> Some("B new place, the old place by its id", 30)
    | true, _, _, "another place" -> Some("C new place, a third place by its id", 20)
    | false, "here", true, _ -> Some("D known place, 'here' before the move", 15)
    | false, "the place they left", _, _ -> Some("E known place, the old place by its id", 10)
    | false, "the place they are at", _, _ -> Some("H known place by its own id (stored with them)", 6)
    | _ -> None

let random = Random 519

let items =
    [ for row in rows do
          match (if read.IsEmpty then groupOf row elif seen.Contains(likeness row) then None else blindGroupOf row) with
          | Some group -> group, row
          | None -> () ]
    |> List.sortByDescending (fun (_, row) -> row.Run)
    |> List.distinctBy (snd >> likeness)
    |> List.distinctBy (fun (_, row) -> row.Narration)
    |> List.groupBy fst
    |> List.collect (fun ((_, wanted), ofGroup) -> List.truncate wanted ofGroup)
    |> List.randomShuffleWith random
    |> List.mapi (fun index ((group, _), row) -> { Item = index + 1; Group = group; Row = row })

let sheet =
    [ for key in items do
          let row = key.Row
          $"## Item {key.Item}\n\nThe heroes were at: {row.Left}\n\nThey end the page at: {row.Came}\n\nLAST PAGE:\n{row.LastPage}\n\nTHE PLAYER WROTE:\n{row.Input}\n\nWHAT HAPPENS:\n{row.Beat}\n\nTHE PAGE:\n{row.Narration}\n\nTHE THING: {row.Thing}\n" ]

Directory.CreateDirectory folder |> ignore
File.WriteAllText(Path.Combine(folder, "sheet.md"), String.concat "\n" sheet)
File.WriteAllLines(Path.Combine(folder, "key.jsonl"), items |> List.map Json.serialize)
for group, count in items |> List.countBy _.Group |> List.sort do printfn $"{count, 4}  {group}"
