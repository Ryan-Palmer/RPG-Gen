// Two blind readings of saved beats (#472), from gather.fsx's rows.
//   dotnet fsi spikes/beat-noise-472/sample.fsx kinds <rows.jsonl> <folder>    (300 beats at random: beats.md, for reader-beats.md)
//   dotnet fsi spikes/beat-noise-472/sample.fsx ties <rows.jsonl> <folder>     (those that a reader called a sign: ties.md, for reader-ties.md)
#load "../same-images-381/common.fsx"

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
      Note: string
      State: string
      LastBeat: string }

type Kind = { Id: int; Beat: string }

let all =
    Jsonl.read<Row> fsi.CommandLineArgs[2]
    |> orFail
    |> List.filter (fun row -> not (row.Story.Contains "-395") && not (row.Story.Contains "soak32"))

let chosen = all |> List.distinctBy _.Beat |> List.randomSampleWith (Random 472) 300
let folder = fsi.CommandLineArgs[3]
let write (name: string) (items: string list) = File.WriteAllText(Path.Combine(folder, name), String.concat "\n\n" items)

/// The state's parts that say what is here and what is known, without the party's sheets.
let known (state: string) =
    let lines = state.Replace("\r", "").Split '\n' |> List.ofArray

    let part (heading: string) =
        lines
        |> List.skipWhile (fun line -> not (line.StartsWith heading))
        |> List.takeWhile (fun line -> line <> "")

    [ "HERE:"; "FACTS:"; "LORE:"; "QUESTS" ] |> List.collect part |> String.concat "\n"

let after =
    let byStory = all |> List.groupBy _.Story |> Map.ofList

    fun (row: Row) ->
        byStory[row.Story]
        |> List.filter (fun other -> other.Number > row.Number && other.Number <= row.Number + 3)
        |> List.sortBy _.Number
        |> List.map (fun other -> $"- PLAYER: {other.Input}\n  THEN: {other.Beat}")
        |> String.concat "\n"

match fsi.CommandLineArgs[1] with
| "kinds" ->
    Directory.CreateDirectory folder |> ignore

    chosen
    |> List.mapi (fun index row -> $"[{index + 1}] PLAYER: {row.Input}\nBEAT: {row.Beat}")
    |> write "beats.md"
| "ties" ->
    let signs =
        Directory.GetFiles(folder, "beats-*.jsonl")
        |> List.ofArray
        |> List.collect (Jsonl.read<Kind> >> orFail)
        |> List.groupBy _.Id
        |> List.filter (snd >> List.forall (fun kind -> kind.Beat = "sign"))
        |> List.map fst
        |> List.sort

    signs
    |> List.map (fun id ->
        let row = chosen[id - 1]
        $"## {id}\nTHE PAGE BEFORE: {row.LastBeat}\nWHAT IS KNOWN:\n{known row.State}{row.Note}\nPLAYER: {row.Input}\nBEAT: {row.Beat}\nTHE NEXT PAGES:\n{after row}")
    |> write "ties.md"

    printfn $"{signs.Length} signs"
| _ -> printfn "kinds | ties"
