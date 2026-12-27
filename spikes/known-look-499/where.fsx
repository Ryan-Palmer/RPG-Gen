// #499: on the sampled looks that code can name, where does the damage enter: the beat, the page, the state? No model.
//   dotnet fsi where.fsx [show]
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
let lines name = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, name)) |> Array.map (fun line -> line.TrimEnd('\r').Split '\t')
let back name = lines name |> Array.map (fun row -> row[0], row[3].StartsWith 'Y') |> Map.ofArray
let one, two = back "named-a.tsv", back "named-b.tsv"
let keys = lines "named-key.tsv"
let wanted = keys |> Array.map (fun row -> row[3]) |> Set.ofArray
let runs = keys |> Array.map (fun row -> (row[3].Split '|')[0]) |> Set.ofArray
let turns =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> runs.Contains run)
    |> Seq.collect Saved.turns
    |> Seq.map (fun turn -> $"{turn.Run}|{turn.Story}|{turn.Page.Number}", turn)
    |> Seq.filter (fun (key, _) -> wanted.Contains key)
    |> Map.ofSeq
let writing = set [ "ledger"; "note"; "book"; "scroll"; "manifest"; "parchment"; "letter"; "map"; "journal"; "paper"; "document"; "page"; "scrap"; "logbook"; "chart"; "blueprint"; "diary"; "inscription"; "tablet"; "log"; "fragment" ]
let rows =
    [ for row in keys do
        if row[1] <> "" then
            let turn = turns[row[3]]
            let isWritten = row[1].Split "; " |> Array.exists (fun name -> not (Set.intersect (Objects.words name) writing).IsEmpty)
            let names = row[1].Split "; " |> Set.ofArray
            let items = turn.Before.Items.Values |> Seq.filter (fun item -> names.Contains item.Name) |> List.ofSeq
            let changed = items |> List.filter (fun item -> turn.After.Items.TryFind item.Id <> Some item) |> List.map _.Name
            row[0], isWritten, (one[row[0]] && two[row[0]]), changed, turn ]
for name, test in [ "a writing", id; "another thing", not ] do
    let group = rows |> List.filter (fun (_, isWritten, _, _, _) -> test isWritten)
    let taken = group |> List.filter (fun (_, _, isBack, _, _) -> isBack)
    let touched = group |> List.filter (fun (_, _, _, changed, _) -> not changed.IsEmpty)
    printfn $"names {name}: {group.Length}, taken back {taken.Length}; the state of the thing changed on {touched.Length}, of the taken back {taken |> List.filter (fun (_, _, _, changed, _) -> not changed.IsEmpty) |> List.length}"
for key, isWritten, isBack, changed, turn in rows do
    if isBack then
        printfn $"\n{key} written {isWritten} changed {changed}\n  BEAT {turn.Page.Beat}"
