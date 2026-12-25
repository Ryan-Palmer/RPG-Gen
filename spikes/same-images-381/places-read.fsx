// #388: every page of the tuning and arrival sets as a blind pair, so the place is counted apart where the page has room for it. No model.
//   dotnet fsi spikes/same-images-381/places-read.fsx make <packet folder> <tune run folder> <arrive run folder>
//   dotnet fsi spikes/same-images-381/places-read.fsx score <packet folder> <answers.jsonl>
#load "arms.fsx"

open System
open System.IO
open RPGGen.Engine
open RPGGen.Eval
open Common
open Arms

type Row =
    { Story: string
      Number: int
      Input: string
      Beat: string
      Facts: string list
      Text: string }

type Key = { Id: string; New: string; Room: bool; Tune: bool }

type Pair =
    { Id: string
      Better: string // A, B or none
      PictureA: bool
      PictureB: bool
      LeftOutA: bool
      LeftOutB: bool
      AddedA: bool
      AddedB: bool }

let packet = fsi.CommandLineArgs[2]
let keyFile = Path.Combine(packet, "key.json")

if fsi.CommandLineArgs[1] = "make" then
    let random = Random 388

    let entries =
        [ "tune", fsi.CommandLineArgs[3]; "arrive", fsi.CommandLineArgs[4] ]
        |> List.collect (fun (set, folder) ->
            let read arm =
                Jsonl.read<Row> (Path.Combine(folder, arm + ".jsonl"))
                |> orFail
                |> List.map (fun row -> (row.Story, row.Number), row)
                |> Map.ofList

            let heads, news = read "head", read "place"

            pagesOf set
            |> List.map (fun turn ->
                let key = turn.Source.Code, turn.Number
                heads[key], news[key], (moved turn || looked turn), (set = "tune")))
        |> List.randomShuffleWith random
        |> List.mapi (fun index (head, fresh, room, tune) ->
            let side = if random.Next 2 = 0 then "A" else "B"
            let a, b = if side = "A" then fresh.Text, head.Text else head.Text, fresh.Text
            let facts = String.concat "; " head.Facts

            { Id = $"P{index + 1}"; New = side; Room = room; Tune = tune },
            $"## P{index + 1}\nThe player wrote: {head.Input}\nWhat happens: {head.Beat}\nFacts: {facts}\n\n### A\n{a}\n\n### B\n{b}\n")

    Directory.CreateDirectory packet |> ignore
    File.WriteAllText(Path.Combine(packet, "pairs.md"), entries |> List.map snd |> String.concat "\n")
    File.WriteAllText(keyFile, entries |> List.map fst |> Json.serialize)
    let count (test: Key -> bool) = entries |> List.filter (fst >> test) |> List.length
    printfn $"{entries.Length} pairs, {count _.Tune} from the tuning set; room for the place on {count _.Room}, {count (fun key -> key.Room && key.Tune)} of them in the tuning set"
else
    let keys = File.ReadAllText keyFile |> Json.deserialize<Key list> |> orFail |> List.map (fun key -> key.Id, key) |> Map.ofList
    let pairs = Jsonl.read<Pair> fsi.CommandLineArgs[3] |> orFail

    if (pairs |> List.map _.Id |> Set.ofList) <> (keys.Keys |> Set.ofSeq) || pairs.Length <> keys.Count then
        failwith "the answers are not one for each pair"

    let show (name: string) (test: Key -> bool) =
        let some = pairs |> List.filter (fun pair -> test keys[pair.Id])
        let isNew side (pair: Pair) = (keys[pair.Id].New = "A") = (side = "A")
        let better = some |> List.filter (fun pair -> pair.Better <> "none")
        let news = better |> List.filter (fun pair -> pair.Better = keys[pair.Id].New) |> List.length

        let both (pickA: Pair -> bool) (pickB: Pair -> bool) =
            let count want = some |> List.filter (fun pair -> if isNew "A" pair = want then pickA pair else pickB pair) |> List.length
            $"new {count true}, head {count false}"

        printfn $"{name}: {some.Length} pairs"
        printfn $"  better page: new {news}, head {better.Length - news}, none {some.Length - better.Length}"
        printfn $"  could picture the place: {both _.PictureA _.PictureB}"
        printfn $"  left out something that matters: {both _.LeftOutA _.LeftOutB}"
        printfn $"  added an event: {both _.AddedA _.AddedB}"

    show "tuning pages" _.Tune
    show "room for the place" _.Room
    show "the party moves (arrival set)" (_.Tune >> not)
    show "no room" (_.Room >> not)
    show "all" (fun _ -> true)
