// The readers' answers beside the key (#507). A yes needs both readers. No model.
//   dotnet fsi spikes/earned-507/tally.fsx <folder of sample.fsx, with answers-1a.txt to answers-4b.txt and clue-answers-a/b.txt>
#load "rows.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open Rows

type Judged =
    { Case: int
      Row: Row
      Page: PageRow
      Told: bool
      Hinted: bool
      Asks: bool
      Person: bool
      OneAsks: bool }

let folder = fsi.CommandLineArgs[1]

let answers reader =
    [ for file in 1..4 do
          for line in File.ReadAllLines(Path.Combine(folder, $"answers-{file}{reader}.txt")) do
              let found = Regex.Match(line, @"^s(\d+) (\d+) told=(\w+) asks=(\w+)")

              if found.Success then
                  (int found.Groups[1].Value, int found.Groups[2].Value), (found.Groups[3].Value, found.Groups[4].Value) ]
    |> Map.ofList

let first, second = answers "a", answers "b"

let pages =
    [ for index, row in read (Path.Combine(folder, "key.jsonl")) |> List.indexed do
          for page in turns row do
              let (toldA, asksA), (toldB, asksB) = first[(index + 1, page.Number)], second[(index + 1, page.Number)]

              { Case = index + 1
                Row = row
                Page = page
                Told = toldA = "yes" && toldB = "yes"
                Hinted = toldA <> "no" && toldB <> "no"
                Asks = asksA <> "no" && asksB <> "no"
                Person = asksA = "person" && asksB = "person"
                OneAsks = asksA <> "no" || asksB <> "no" } ]

let cases = pages |> List.groupBy _.Case |> List.map snd
let share name list = printfn "%s: %d" name (List.length list)

let agree (read: string * string -> bool) =
    first |> Map.filter (fun key answer -> read answer = read second[key]) |> Map.count

printfn $"""{pages.Length} pages; agree told {agree (fst >> (=) "yes")}, asks {agree (snd >> (<>) "no")}"""

/// A page asks in time when the truth is in the notes and no page before it told it.
let asked =
    [ for case in cases do
          for page in case do
              let toldBefore = case |> List.exists (fun other -> other.Told && other.Page.Number < page.Page.Number)
              if page.Asks && page.Page.Shown && not toldBefore then page ]

let outcome (case: Judged list) =
    let what =
        if case |> List.exists _.Told then "told"
        elif case |> List.exists (fun page -> inLore page.Row page.Page) then "only the lore"
        else "nobody"

    let who =
        if asked |> List.exists (fun page -> page.Case = case.Head.Case) then "asked"
        elif case |> List.exists (fun page -> page.OneAsks && page.Page.Shown) then "one reader says asked"
        else "not asked"

    $"{what}, {who}"

let counted label rows = rows |> List.countBy label |> List.sort |> List.iter (fun (name, count) -> printfn $"  {name}: {count}")

for name, some in [ "all", cases; "answers aloud", cases |> List.filter (fun case -> answersAloud case.Head.Row) ] do
    printfn $"\nsecrets, {name}: {some.Length}"
    some |> counted outcome
    share "  a hint or a part only" (some |> List.filter (fun case -> List.exists _.Hinted case && not (List.exists _.Told case)))

printfn $"\nasked in time: {asked.Length}, told {asked |> List.filter _.Told |> List.length}; not told:"

asked
|> List.filter (_.Told >> not)
|> counted (fun page ->
    let lost, won = rolled "false" page.Page, rolled "true" page.Page

    let rolls =
        match lost, won with
        | true, false -> "every roll lost"
        | true, true -> "one lost, one won"
        | false, true -> "rolls won"
        | false, false -> "no roll"

    let kind = if page.Person then "person" else "look"
    let reply = if page.Page.Replied then ", somebody answered" else ""
    $"{kind}, {rolls}{reply}")

let given reader =
    File.ReadAllLines(Path.Combine(folder, $"clue-answers-{reader}.txt"))
    |> Array.filter ((<>) "")
    |> Array.map (fun line -> line.Substring(line.IndexOf '=' + 1))
    |> Array.toList

printfn "\nclues that count as found, both readers:"
List.zip (given "a") (given "b") |> counted (fun (one, other) -> if one = other then one else $"{one} or {other}")
