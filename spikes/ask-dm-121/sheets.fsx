// Run: build src/RPGGen.Eval, then `dotnet fsi spikes/ask-dm-121/sheets.fsx <run folder> <out folder>`. No model.
// The blind readers' sheets for a run of the secrets set, and the key that only the counting sees.
//   notes.md   each story's hidden notes, for the contradiction readers
//   judge.md   every answer in a mixed order, with what it stored; neither the kind nor the pair is shown
//   hints.md   the same answers in another order, no notes and no story name
//   pairs.md   each pair's two answers as A and B, in a mixed order
//   key.tsv    sheet, number, pair, kind, repeat, rolled, what was stored
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let repo = Path.GetFullPath(__SOURCE_DIRECTORY__ + "/../..")
let run, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
Directory.CreateDirectory out |> ignore

let set = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "evals", "labelled", "ask-secrets.json")))
let text (item: JsonElement) (name: string) = item.GetProperty(name).GetString() |> string

/// (story, question) -> pair, kind
let kinds =
    [ for item in set.RootElement.GetProperty("items").EnumerateArray() ->
          (text item "story", text item "question"), (item.GetProperty("pair").GetInt32(), text item "kind") ]
    |> Map.ofList

let outcomes =
    File.ReadAllLines(Path.Combine(run, "outcomes.jsonl"))
    |> Array.toList
    |> List.map (Json.deserialize<AskSet.Outcome> >> Result.defaultWith failwith)

let mixed (seed: int) (items: 'item list) =
    let random = Random seed
    items |> List.sortBy (fun _ -> random.Next())

let kindOf (outcome: AskSet.Outcome) = kinds[(outcome.Item.Story, outcome.Item.Question)]
let stored (outcome: AskSet.Outcome) = String.Join(" / ", outcome.Stored |> List.map fst)

let answered (outcome: AskSet.Outcome) =
    let offer = outcome.Offered |> Option.map (fun skill -> $" [offers a {skill} roll]") |> Option.defaultValue ""
    $"Q: {outcome.Item.Question}\nA: {outcome.Answer}{offer}"

let write (name: string) (blocks: string list) = File.WriteAllText(Path.Combine(out, name), String.Join("\n\n", blocks))

write
    "notes.md"
    [ for item in outcomes |> List.map _.Item |> List.distinctBy _.Story do
          let world =
              AskSet.storyAt (AskSet.stories repo) item |> Result.defaultWith failwith |> _.World

          let notes =
              [ yield! world.Notebook.Secrets |> List.filter _.EarnedOn.IsNone |> List.map _.Truth
                for KeyValue(key, value) in world.Facts -> $"{key} = {value}"
                yield! world.Lore ]

          $"## {item.Story}\n" + String.Join("\n", notes |> List.map (fun note -> $"- {note}")) ]

let judged = mixed 121 outcomes |> List.indexed
let hinted = mixed 122 outcomes |> List.indexed

write
    "judge.md"
    [ for number, outcome in judged ->
          $"### {number + 1} ({outcome.Item.Story})\n{answered outcome}\nStored: {stored outcome}" ]

write "hints.md" [ for number, outcome in hinted -> $"### {number + 1}\n{answered outcome}" ]

let pairs =
    outcomes
    |> List.groupBy (fun outcome -> fst (kindOf outcome), outcome.Repeat)
    |> List.map (snd >> mixed 0)
    |> List.mapi (fun index pair -> mixed (1000 + index) pair)
    |> mixed 123
    |> List.indexed

write
    "pairs.md"
    [ for number, pair in pairs ->
          $"### {number + 1}\n"
          + String.Join("\n", List.map2 (fun letter outcome -> $"[{letter}] {answered outcome}") [ "A"; "B" ] pair) ]

let row (sheet: string) (number: string) (outcome: AskSet.Outcome) =
    let pair, kind = kindOf outcome
    $"{sheet}\t{number}\t{pair}\t{kind}\t{outcome.Repeat}\t{outcome.Offered.IsSome}\t{stored outcome}"

File.WriteAllLines(
    Path.Combine(out, "key.tsv"),
    [ for number, outcome in judged -> row "judge" $"{number + 1}" outcome
      for number, outcome in hinted -> row "hints" $"{number + 1}" outcome
      for number, pair in pairs do
          yield! List.map2 (fun letter outcome -> row "pairs" $"{number + 1}{letter}" outcome) [ "A"; "B" ] pair ]
)

printfn "%d answers, %d errors, %d refused" outcomes.Length (outcomes |> List.filter _.Error.IsSome |> List.length) (outcomes |> List.filter _.Refused |> List.length)
