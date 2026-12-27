// #435: one hero goes and the whole party is moved: the count by build, from draw.fsx's lines and two blind labellers'
// a.txt and b.txt ("<id> party|one|no", one id for each different line). No model.
//   dotnet fsi spikes/one-goes-435/count.fsx <folder>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Eval
open RPGGen.Engine

type Line = { Id: string; Run: string; Commit: string; Truths: bool; Button: bool; Story: string; Page: int; Moved: bool; Sent: bool; BySide: bool; Repaired: bool; Input: string }

let folder = fsi.CommandLineArgs[1]
let key = Jsonl.read<Line> $"{folder}/key.jsonl" |> Result.defaultWith failwith
let inputs = key |> List.map (fun line -> line.Id, line.Input) |> Map.ofList

let labels name =
    File.ReadAllLines $"{folder}/{name}"
    |> Array.map (fun line -> line.Split([| ' '; '\t' |], StringSplitOptions.RemoveEmptyEntries))
    |> Array.filter (fun parts -> parts.Length = 2)
    |> Array.map (fun parts -> inputs[parts[0]], parts[1])
    |> Map.ofArray

let a, b = labels "a.txt", labels "b.txt"
printfn "agree on %d of %d different lines" (a |> Map.filter (fun input label -> b[input] = label) |> Map.count) a.Count
let isBoth label (line: Line) = a[line.Input] = label && b[line.Input] = label
let count test lines = lines |> List.filter test |> List.length

// All pages of each group, from draw.fsx's own print: before, truths, button.
let stayedPages = Map [ "before", 12056 - 927; "truths", 281 - 14; "button", 792 - 81 ]
let groupOf line = if line.Button then "button" elif line.Truths then "truths" else "before"

for group, lines in key |> List.groupBy groupOf do
    let moved, stayed = lines |> List.partition _.Moved
    let weight = if group = "button" then float stayedPages[group] / float stayed.Length else float (stayedPages["before"] + stayedPages["truths"]) / 500.
    printfn "\n%s: moved %d, stayed drawn %d (each stands for %.1f)" group moved.Length stayed.Length weight

    for label in [ "party"; "one"; "no" ] do
        let went, stay = moved |> count (isBoth label), stayed |> count (isBoth label)
        printfn "  %s: moved %d, stayed drawn %d; moves on %.0f%% of such pages" label went stay (100. * float went / max 1. (float went + weight * float stay))

    let ones = moved |> List.filter (isBoth "one")
    printfn "  one hero, all moved: %d pages, %d different lines, %d repaired, %d by the older question, %d with the dropped question on" ones.Length (ones |> List.distinctBy _.Input |> List.length) (ones |> count _.Repaired) (ones |> count _.BySide) (ones |> count _.Sent)

    for run, ofRun in ones |> List.groupBy _.Run do
        printfn "    %s %s: %d" run ofRun[0].Commit ofRun.Length

printfn ""
for line in key |> List.filter (fun line -> line.Moved && isBoth "one" line) |> List.sortBy _.Run do
    printfn "%s %s %s p%d %s" (groupOf line) line.Run line.Story line.Page line.Input
