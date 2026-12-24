/// #284: the built rule on the dropped rows that are on no sheet, which may tune it (`draw.fsx` wrote them to rest.md, by their number).
#load "rule.fsx"
open System
open System.IO
open RPGGen.Core
open Rule
let numbers = File.ReadAllLines fsi.CommandLineArgs[1] |> Array.filter _.StartsWith("## ") |> Array.map (fun line -> int (line.Split(' ')[1])) |> Set.ofArray
for index, (turn, item, op, _) in takings |> List.indexed do
    if numbers.Contains index then
        let texts = turn.Page.Input :: turn.Page.Beat :: (turn.Page.Actions |> List.map _.Intent)
        let _, dropped = LetGo.dropUntold turn.Before texts.Head texts.Tail turn.Accepted
        printfn "ROW %d %s %s" index item.Name (if dropped |> List.exists (fun out -> out.Op = op) then "dropped" else "KEPT")
