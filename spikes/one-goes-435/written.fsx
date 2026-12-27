// #435: the count like with like, on stories that a player-bot wrote (`-long`, `-curious`): draw.fsx's written.jsonl and
// every pair of blind labels there is for their lines. No model.
//   dotnet fsi spikes/one-goes-435/written.fsx <folder> <lines.txt>:<a>:<b>...
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Eval
open RPGGen.Engine

type Line = { Run: string; Truths: bool; Button: bool; Story: string; Page: int; Moved: bool; Sent: bool; Input: string }

let folder :: sources = fsi.CommandLineArgs |> Array.toList |> List.tail
let pages = Jsonl.read<Line> $"{folder}/written.jsonl" |> Result.defaultWith failwith

let labels =
    [ for source in sources do
          let parts = source.Split '|'
          let read (file: string) (separator: char) =
              File.ReadAllLines file
              |> Array.filter (fun line -> line.Trim() <> "")
              |> Array.map (fun line -> let at = line.IndexOf separator in line.Substring(0, at), line.Substring(at + 1).Trim())
              |> Map.ofArray

          let lines, a, b = read parts[0] '\t', read parts[1] ' ', read parts[2] ' '
          for KeyValue(id, input) in lines do
              if a.ContainsKey id && b.ContainsKey id then input, (if a[id] = b[id] then a[id] else "in doubt") ]
    |> Map.ofList

let groupOf line = if line.Button then "3 with the button's note and #523" elif line.Truths then "2 with #507 (the old twelve)" else "1 before 25 December noon"

for group, lines in pages |> List.groupBy groupOf |> List.sortBy fst do
    let label line = labels.TryFind(line.Input.ReplaceLineEndings(" ").Trim())
    let moved, stayed = lines |> List.partition _.Moved
    let known = stayed |> List.filter (label >> Option.isSome)
    let weight = float stayed.Length / float (max 1 known.Length)
    printfn "%s: %d pages, %d stories; moved %d (labelled %d); stayed labelled %d of %d" group lines.Length (lines |> List.distinctBy (fun line -> line.Run, line.Story) |> List.length) moved.Length (moved |> List.filter (label >> Option.isSome) |> List.length) known.Length stayed.Length

    for wanted in [ "one"; "party"; "no" ] do
        let went = moved |> List.filter (fun line -> label line = Some wanted) |> List.length
        let stay = known |> List.filter (fun line -> label line = Some wanted) |> List.length
        let all = float went + weight * float stay
        printfn "    %-5s moved %d of about %.0f (%.0f%%); %.1f in 100 pages; stayed labelled %d" wanted went all (100. * float went / max 1. all) (100. * float went / float lines.Length) stay
