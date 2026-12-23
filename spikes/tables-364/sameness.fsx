// #364, no model: how alike the rows of a table are in their words, and how often two stories would roll the same part.
// Usage (after dotnet build src/RPGGen.Core): dotnet fsi spikes/tables-364/sameness.fsx
#r "../../src/RPGGen.Core/bin/Debug/net11.0/RPGGen.Core.dll"
#load "shared.fsx"

open System
open System.IO
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows
open Shared

let percent value = $"{100.0 * value:F1}%%"

printfn "Words shared by two rows of one table (mean; most alike pair; pairs over 30%%), drafts against kept"
for table in tables |> List.except [ "trades" ] do
    let measure path =
        let rows = read path |> List.map (subject table >> stems) |> Array.ofList
        let scores = [ for i in 0 .. rows.Length - 1 do for j in i + 1 .. rows.Length - 1 -> overlap rows[i] rows[j] ]
        $"{rows.Length,4} rows {percent (List.average scores),6} {percent (List.max scores),7} {scores |> List.filter (fun score -> score > 0.3) |> List.length,4}"
    printfn $"""  {table,-9} {measure $"{folder}/all-{table}.jsonl"}  ->  {measure $"{folder}/final-{table}.jsonl"}"""

let rng = Random 364
let stories = 600

/// `count` different rows of those that a story could roll.
let draw count (rows: int) = (let all = [| 0 .. rows - 1 |] in rng.Shuffle all; all |> Array.truncate count |> Set.ofArray)

let compare label count rows =
    let drawn = Array.init stories (fun _ -> draw count rows)
    let shared = [ for i in 0 .. stories - 1 do for j in i + 1 .. stories - 1 -> float (Set.intersect drawn[i] drawn[j]).Count ]
    printfn $"  {label,-34} {count,3} of {rows,4}: share {List.average shared:F2}, any {percent (shared |> List.filter (fun n -> n > 0.0) |> List.length |> fun n -> float n / float shared.Length)}"

printfn "Two stories: rows they share on average, and how often they share any"
compare "threat" 1 Threats.threats.Length
compare "want" 6 Wants.wants.Length
compare "secret" 6 Secrets.secrets.Length
compare "manner" 6 Manners.manners.Length
compare "trade" 6 Trades.trades.Length
compare "thing" 3 Things.things.Length
for setting in [ Setting.City; Setting.Coast; Setting.Water; Setting.Farm; Setting.Mountain; Setting.Under; Setting.Wild ] do
    compare $"place, {setting} only" 14 (Places.places |> List.filter (fun row -> suits row.Settings (Set.singleton setting)) |> List.length)
compare "place, city and coast" 14 (Places.places |> List.filter (fun row -> suits row.Settings (set [ Setting.City; Setting.Coast ])) |> List.length)
compare "place, farm, wild and mountain" 14 (Places.places |> List.filter (fun row -> suits row.Settings (set [ Setting.Farm; Setting.Wild; Setting.Mountain ])) |> List.length)
compare "stops on the road" 5 OnTheRoad.met.Length
compare "nights" 3 Camp.seeds.Length
for family in PeopleNames.families do compare $"names, family {family.Key}" 6 (names family).Length
printfn "The first tables of #327, for comparison"
compare "want" 7 10
compare "secret" 7 8
compare "thing" 3 10
