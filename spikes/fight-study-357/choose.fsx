// #357: choose the fights to read, from saved.fsx's list. Recent builds only (21 Dec on), one fight for each scenario and
// seed (the shuffle is seeded), at least two round pages or an end. All 9 scripted fights, then others: a third or so that the
// party lost, fled or that the foes left, the rest as they come. Usage: dotnet fsi choose.fsx <list.tsv> <wanted>
open System.IO

let rows = File.ReadAllLines fsi.CommandLineArgs[1] |> Array.map _.Split('\t') |> Array.filter (fun row -> row.Length > 10 && row[0] >= "20261221")
let scripted = set [ "bell-bandits"; "compass-wolves"; "greyhollow-goblins" ]
let shuffled = Array.copy rows
System.Random(357).Shuffle shuffled

let one = shuffled |> Array.filter (fun row -> int row[9] >= 2 || row[10] <> "running") |> Array.distinctBy (fun row -> row[1], row[2])
let known, others = one |> Array.partition (fun row -> scripted.Contains row[1])
let rare, common = others |> Array.partition (fun row -> List.contains row[10] [ "PartyFell"; "Fled"; "Routed"; "Surrendered" ])
let left = int fsi.CommandLineArgs[2] - known.Length
let rareTaken = rare |> Array.truncate (left / 3)
let chosen = Array.concat [ known; rareTaken; common |> Array.truncate (left - rareTaken.Length) ]

chosen
|> Array.iteri (fun index row -> printfn "%s" (String.concat "\t" (sprintf "f%02d" (index + 1) :: List.ofArray row[0..4] @ [ row[8]; row[9]; row[10] ])))
