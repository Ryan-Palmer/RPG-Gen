// A packet for a blind reader: one arm's pages beside another's, from the same beats (#381). No model.
//   dotnet fsi spikes/same-images-381/readers.fsx make <run folder> <head arm> <new arm> <packet folder>
//   dotnet fsi spikes/same-images-381/readers.fsx score <packet folder> <answers.jsonl>
// 30 pairs, then 6 pairs of sets of 6 pages from six stories, no page used twice. key.json says which side is new.
#load "common.fsx"

open System
open System.IO
open RPGGen.Engine
open RPGGen.Eval
open Common

type Row =
    { Story: string
      Number: int
      Input: string
      Beat: string
      Facts: string list
      Text: string }

type Key = { Id: string; New: string }

type Pair =
    { Id: string
      Better: string // A, B or none
      PictureA: bool
      PictureB: bool
      LeftOutA: bool
      LeftOutB: bool
      AddedA: bool
      AddedB: bool }

type Set = { Id: string; Repeats: string; Better: string }

let folder = fsi.CommandLineArgs[2]

if fsi.CommandLineArgs[1] = "make" then
    let head, fresh, packet = fsi.CommandLineArgs[3], fsi.CommandLineArgs[4], fsi.CommandLineArgs[5]
    let read arm = Jsonl.read<Row> (Path.Combine(folder, arm + ".jsonl")) |> orFail
    let news = read fresh |> List.map (fun row -> (row.Story, row.Number), row) |> Map.ofList
    let random = Random 381

    let pages =
        read head
        |> List.choose (fun row -> news.TryFind(row.Story, row.Number) |> Option.map (fun other -> row, other))
        |> List.randomShuffleWith random

    // Round the stories, so each set of six has six of them.
    let round =
        pages
        |> List.groupBy (fun (row, _) -> row.Story)
        |> List.collect (snd >> List.indexed)
        |> List.sortBy fst
        |> List.map snd

    let sets, pairs = List.splitAt 36 round
    let sides () = if random.Next 2 = 0 then "A" else "B"
    let place side (head: string) (fresh: string) = if side = "A" then fresh, head else head, fresh
    let line = String.concat "\n"

    let pairTexts =
        pairs
        |> List.truncate 30
        |> List.mapi (fun index (head, fresh) ->
            let side = sides ()
            let a, b = place side head.Text fresh.Text
            let facts = String.concat "; " head.Facts

            { Id = $"P{index + 1}"; New = side },
            $"## P{index + 1}\nThe player wrote: {head.Input}\nWhat happens: {head.Beat}\nFacts: {facts}\n\n### A\n{a}\n\n### B\n{b}\n")

    let setTexts =
        sets
        |> List.chunkBySize 6
        |> List.mapi (fun index some ->
            let side = sides ()
            let join pick = some |> List.map pick |> String.concat "\n\n---\n\n"
            let a, b = place side (join (fst >> _.Text)) (join (snd >> _.Text))
            { Id = $"S{index + 1}"; New = side }, $"## S{index + 1}\n\n### A\n{a}\n\n### B\n{b}\n")

    Directory.CreateDirectory packet |> ignore
    File.WriteAllText(Path.Combine(packet, "pairs.md"), pairTexts |> List.map snd |> line)
    File.WriteAllText(Path.Combine(packet, "sets.md"), setTexts |> List.map snd |> line)
    File.WriteAllText(Path.Combine(packet, "key.json"), pairTexts @ setTexts |> List.map fst |> Json.serialize)
    printfn $"{pairTexts.Length} pairs, {setTexts.Length} sets"
else
    let key =
        File.ReadAllText(Path.Combine(folder, "key.json"))
        |> Json.deserialize<Key list>
        |> orFail
        |> List.map (fun key -> key.Id, key.New)
        |> Map.ofList

    let lines = File.ReadAllLines fsi.CommandLineArgs[3] |> List.ofArray |> List.filter (String.IsNullOrWhiteSpace >> not)
    let pairs = lines |> List.filter _.Contains("PictureA") |> List.map (Json.deserialize<Pair> >> orFail)
    let sets = lines |> List.filter _.Contains("Repeats") |> List.map (Json.deserialize<Set> >> orFail)
    let count (some: bool list) = some |> List.filter id |> List.length
    let sideOf id' (a: bool) (b: bool) = if key[id'] = "A" then a, b else b, a // new, head

    let both (name: string) (pick: Pair -> bool * bool) =
        let found = pairs |> List.map (fun pair -> pick pair ||> sideOf pair.Id)
        printfn $"{name}: new {count (List.map fst found)}, head {count (List.map snd found)} of {pairs.Length}"

    let chosen (answers: (string * string) list) =
        let news = answers |> List.filter (fun (id', side) -> side = key[id']) |> List.length
        let none = answers |> List.filter (fun (_, side) -> side = "none") |> List.length
        $"new {news}, head {answers.Length - news - none}, none {none}"

    printfn "better page: %s" (pairs |> List.map (fun pair -> pair.Id, pair.Better) |> chosen)
    both "could picture the place" (fun pair -> pair.PictureA, pair.PictureB)
    both "left out something that matters" (fun pair -> pair.LeftOutA, pair.LeftOutB)
    both "added an event" (fun pair -> pair.AddedA, pair.AddedB)
    printfn "set that repeats itself more: %s" (sets |> List.map (fun set -> set.Id, set.Repeats) |> chosen)
    printfn "better set: %s" (sets |> List.map (fun set -> set.Id, set.Better) |> chosen)
