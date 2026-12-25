// #511: the readers' sample, from the rows of gather.fsx. No model. Each different line of a player counts once in a group; the stand-offs with a foe (foe-*) are left out.
//   dotnet fsi spikes/slow-511/sample.fsx <rows.jsonl> <out folder>             the first sheets and key.jsonl
//   dotnet fsi spikes/slow-511/sample.fsx <rows.jsonl> <out folder> second      after gave-a.jsonl and gave-b.jsonl: the second sheets
#load "../same-images-381/common.fsx"

open System
open System.IO
open RPGGen.Engine
open RPGGen.Eval
open Common

type Roll = { Hero: string; Check: string; Look: bool; Dc: int; Bonus: int; Best: int; Advantage: string; Won: bool }
type Next = { Number: int; Input: string; Narration: string }

type Row =
    { Story: string
      Scenario: string
      Number: int
      Input: string
      Looks: bool
      Goes: bool
      Arrived: bool
      Checks: Roll list
      Place: string
      AfterPlace: string
      Things: string list
      People: string list
      Ways: string list
      Clues: string list
      Previous: string
      Narration: string
      Later: Next list }

type Key = { Id: int; Group: string; Story: string; Number: int }
type Gave = { Id: int; Act: string; Gave: string; What: string; Next: bool }

let rows =
    Jsonl.read<Row> fsi.CommandLineArgs[1]
    |> orFail
    |> List.filter (fun row -> not (row.Scenario.StartsWith "foe-"))
    |> List.distinctBy _.Narration

let out = fsi.CommandLineArgs[2]

let group (row: Row) =
    let looks = row.Checks |> List.filter _.Look

    if not looks.IsEmpty then
        if looks |> List.forall _.Won then "look won"
        elif row.Checks |> List.exists _.Won then "look mixed"
        else "look lost"
    elif row.Looks then
        if row.Checks.IsEmpty then "look, no roll" else "look, another roll"
    elif row.Arrived then "comes to a new place"
    else "goes on"

let wanted =
    [ "look won", 50; "look mixed", 30; "look lost", 50; "look, no roll", 30; "look, another roll", 20; "comes to a new place", 25; "goes on", 20 ]

let write (name: string) (blocks: string list) =
    File.WriteAllText(Path.Combine(out, name), String.concat "\n\n" blocks + "\n")

let bullets (title: string) (items: string list) =
    if items.IsEmpty then $"{title}: none" else title + ":\n" + (items |> List.map (fun item -> "- " + item) |> String.concat "\n")

let pageOf (key: Key) = rows |> List.find (fun row -> row.Story = key.Story && row.Number = key.Number)

if fsi.CommandLineArgs.Length < 4 then
    Directory.CreateDirectory out |> ignore
    let rng = Random 511
    let shuffled (list: 'item list) = list |> List.map (fun item -> rng.Next(), item) |> List.sortBy fst |> List.map snd

    let lines =
        rows |> shuffled |> List.distinctBy (fun row -> group row, row.Input) |> List.groupBy group |> Map.ofList

    for name, _ in wanted do
        printfn $"{name}: {rows |> List.filter (group >> (=) name) |> List.length} pages, {lines[name].Length} different lines"

    let drawn =
        wanted
        |> List.collect (fun (name, count) -> List.truncate count lines[name] |> List.map (fun row -> name, row))
        |> shuffled
        |> List.mapi (fun index (name, row) -> { Id = index + 1; Group = name; Story = row.Story; Number = row.Number }, row)

    File.WriteAllLines(Path.Combine(out, "key.jsonl"), drawn |> List.map (fst >> Json.serialize))

    write
        "pages.md"
        [ for key, row in drawn -> $"## {key.Id}\n\nThe page before:\n{row.Previous}\n\nThe player's line: {row.Input}\n\nThe page:\n{row.Narration}" ]
else
    let keys = Jsonl.read<Key> (Path.Combine(out, "key.jsonl")) |> orFail
    let read name = Jsonl.read<Gave> (Path.Combine(out, name)) |> orFail
    let both = List.zip3 keys (read "gave-a.jsonl") (read "gave-b.jsonl")
    let explores = both |> List.filter (fun (_, first, second) -> first.Act <> "other" && second.Act <> "other")

    write
        "there.md"
        [ for key, _, _ in explores do
              let row = pageOf key

              String.concat
                  "\n\n"
                  [ $"## {key.Id}"
                    "The page before:\n" + row.Previous
                    "Known to the storyteller before this page"
                    "The place: " + row.Place
                    bullets "Things lying here" row.Things
                    bullets "People here" row.People
                    bullets "Ways on" row.Ways
                    bullets "Hidden clues that may be found now" row.Clues
                    if row.Arrived then "The place they come to: " + row.AfterPlace
                    "The player's line: " + row.Input ] ]

    write
        "later.md"
        [ for key, first, second in explores do
              let row = pageOf key

              if first.Gave = "definite" && second.Gave = "definite" && row.Later.Length >= 4 then
                  String.concat
                      "\n\n"
                      [ $"## {key.Id}"
                        "The player's line: " + row.Input
                        "The page:\n" + row.Narration
                        $"What two readers say it gave: \"{first.What}\"; \"{second.What}\""
                        for next in row.Later do
                            $"Page +{next.Number - key.Number}. The player: {next.Input}\n{next.Narration}" ] ]
