// #511: the readers' sheets of the test, and of the question how hard the looks are. No model.
//   dotnet fsi spikes/slow-511/sheets.fsx hard <rows.jsonl> <out folder>
//   dotnet fsi spikes/slow-511/sheets.fsx test <rows.jsonl> <out folder> <head.jsonl> <new.jsonl>    two sheets; each holds one page of every look
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Engine
open RPGGen.Eval

type Check = { Look: bool; Dc: int; Check: string }

type Row =
    { Story: string
      Number: int
      Scenario: string
      Input: string
      Intents: string list
      Checks: Check list
      Place: string
      Things: string list
      People: string list
      Ways: string list
      Clues: string list
      Previous: string
      Narration: string }

type Taken = { Story: string; Number: int; Input: string; Dice: string; Page: string; Earlier: string list }

let read file = Jsonl.read file |> Result.defaultWith failwith
let mode, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[3]
let rows: Row list = read fsi.CommandLineArgs[2] |> List.filter (fun row -> not (row.Scenario.StartsWith "foe-"))
let rng = Random 5112
let shuffled (list: 'item list) = list |> List.map (fun item -> rng.Next(), item) |> List.sortBy fst |> List.map snd
let write (name: string) (lines: string list) (between: string) = File.WriteAllText(Path.Combine(out, name), String.concat between lines + "\n")

let bullets (title: string) (items: string list) =
    if items.IsEmpty then $"{title}: none" else title + ":\n" + (items |> List.map (fun item -> "- " + item) |> String.concat "\n")

Directory.CreateDirectory out |> ignore

if mode = "hard" then
    // One check on the page, a look, so the line, the intent and the DC belong together.
    let lines =
        rows
        |> List.filter (fun row -> row.Checks.Length = 1 && row.Checks.Head.Look && row.Intents.Length = 1)
        |> shuffled
        |> List.distinctBy _.Input

    let drawn =
        [ 10, 25; 15, 50; 20, 10 ]
        |> List.collect (fun (dc, count) -> lines |> List.filter (fun row -> row.Checks.Head.Dc = dc) |> List.truncate count)
        |> shuffled
        |> List.indexed

    write "hard-key.jsonl" [ for index, row in drawn -> Json.serialize {| Id = index + 1; Dc = row.Checks.Head.Dc; Check = row.Checks.Head.Check; Story = row.Story; Number = row.Number |} ] "\n"

    write
        "hard.md"
        [ for index, row in drawn ->
              String.concat
                  "\n\n"
                  [ $"## {index + 1}"
                    "The place: " + row.Place
                    bullets "People here" row.People
                    "The page before:\n" + row.Previous
                    "The player's line: " + row.Input
                    "What the hero sets out to do: " + row.Intents.Head ] ]
        "\n\n"
else
    let head, now: Taken list * Taken list = read fsi.CommandLineArgs[4], read fsi.CommandLineArgs[5]
    let pairs = List.zip head now |> List.filter (fun (head, now) -> head.Page <> "" && now.Page <> "")
    printfn $"looks with both pages: {pairs.Length}"

    let halves =
        shuffled pairs |> List.map (fun (head, now) -> if rng.Next 2 = 0 then ("head", head), ("new", now) else ("new", now), ("head", head))

    let items =
        (halves |> List.map fst |> List.map (fun item -> 1, item)) @ (halves |> List.map snd |> shuffled |> List.map (fun item -> 2, item))
        |> List.mapi (fun index (sheet, (arm, taken)) -> index + 1, sheet, arm, taken)

    write "test-key.jsonl" [ for id, sheet, arm, taken in items -> Json.serialize {| Id = id; Sheet = sheet; Arm = arm; Story = taken.Story; Number = taken.Number; Dice = taken.Dice |} ] "\n"

    for sheet in 1..2 do
        write
            $"test-{sheet}.md"
            [ for id, own, _, taken in items do
                  if own = sheet then
                      let row = rows |> List.find (fun row -> row.Story = taken.Story && row.Number = taken.Number)

                      String.concat
                          "\n\n"
                          [ $"## {id}"
                            "The place: " + row.Place
                            bullets "Things lying here" row.Things
                            bullets "People here" row.People
                            bullets "Ways on" row.Ways
                            bullets "Hidden clues" (row.Clues |> List.mapi (fun index clue -> $"{index + 1}. {clue}"))
                            for index, page in List.indexed taken.Earlier do
                                $"Earlier page {index + 1}:\n{page}"
                            "The player's line: " + taken.Input
                            "The page:\n" + taken.Page ] ]
            "\n\n"
