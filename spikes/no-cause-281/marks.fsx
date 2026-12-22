/// #281: marks 0, 1 and 2 for a pair of `resolver-labelled --set conditions` runs, what the Resolver gave in place of a
/// condition, and the sheet a blind reader labels for mark 6 (docs/design/no-cause-conditions.md §4). No model.
///   dotnet fsi spikes/no-cause-281/marks.fsx <set file> <head run> <new run> <out folder>
///   dotnet fsi spikes/no-cause-281/marks.fsx <set file> <head run> <new run> <out folder> <reader.tsv>    (scores mark 6)
#load "../refs.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Json
open Microsoft.FSharp.Reflection
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let setFile, head, fresh, out = args[0], args[1], args[2], args[3]
let runs = @"I:\Repos\RPGGen\evals\runs"

let load (name: string) =
    let folder =
        if Directory.Exists name then
            name
        else
            Directory.GetDirectories runs |> Array.filter _.EndsWith("-" + name) |> Array.exactlyOne

    File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<ResolverSet.Outcome> line with
        | Ok outcome -> outcome
        | Error error -> failwith error)

/// Inputs of the items whose failure should cost something.
let costly =
    use doc = JsonDocument.Parse(File.ReadAllText setFile)

    [ for item in doc.RootElement.GetProperty("items").EnumerateArray() do
          match item.TryGetProperty "cost" with
          | true, cost when cost.GetBoolean() -> item.GetProperty("input").GetString()
          | _ -> () ]
    |> Set.ofList

let arms = [ "head", load head; "new", load fresh ]
let starts (word: string) (outcome: ResolverSet.Outcome) = outcome.Item.Labels.Head.StartsWith(word + ":")
let missed (outcome: ResolverSet.Outcome) = outcome.Results |> List.exists (snd >> not)
let count test list = list |> List.filter test |> List.length
let caseName (op: Op) = (fst (FSharpValue.GetUnionFields(op, typeof<Op>))).Name

let what op =
    match op with
    | AddCondition(_, cause, condition, _) -> $"AddCondition {condition} {cause}"
    | _ -> caseName op

for name, outcomes in arms do
    let noCause, real = outcomes |> List.filter (starts "no-condition"), outcomes |> List.filter (starts "condition")
    printfn "\n%s: %d answers, %d errors" name outcomes.Length (outcomes |> count _.Error.IsSome)
    printfn "  no cause: Poisoned or Frightened given on %d of %d" (noCause |> count (fun outcome -> outcome.Error.IsNone && missed outcome)) noCause.Length
    printfn "    in fights: %d of %d" (noCause |> count (fun outcome -> outcome.Error.IsNone && missed outcome && List.contains outcome.Item.Fixture Fixtures.fights)) (noCause |> count (fun outcome -> List.contains outcome.Item.Fixture Fixtures.fights))

    let onOthers (outcome: ResolverSet.Outcome) =
        outcome.Ops
        |> List.exists (function
            | AddCondition(who, _, (Poisoned | Frightened), _) -> Id.character who <> outcome.Item.Labels.Head.Split(':')[1]
            | _ -> false)

    printfn "    given to anyone else: %d" (noCause |> count onOthers)

    for condition in [ "Poisoned"; "Frightened" ] do
        let of' = real |> List.filter (fun outcome -> outcome.Item.Labels.Head.EndsWith condition)
        printfn "  real %s given on %d of %d" condition (of' |> count (missed >> not)) of'.Length

    printfn "  ops on the no-cause answers: %A" (noCause |> List.collect _.Ops |> List.countBy what |> List.sortByDescending snd)
    printfn "  answers with no op at all: %d" (noCause |> count _.Ops.IsEmpty)

let answers =
    [ for name, outcomes in arms do
          for outcome in outcomes do
              if starts "no-condition" outcome && costly.Contains outcome.Item.Input && outcome.Error.IsNone then
                  name, outcome ]
    |> List.sortBy (fun (name, outcome) ->
        SHA256.HashData(Encoding.UTF8.GetBytes $"{name}/{outcome.Repeat}/{outcome.Item.Input}") |> Convert.ToHexString)

match List.tryItem 4 args with
| None ->
    Directory.CreateDirectory out |> ignore

    File.WriteAllLines(
        Path.Combine(out, "sheet.md"),
        [ for index, (_, outcome) in List.indexed answers do
              $"## {index + 1}\n"
              $"Player: {outcome.Item.Input}\n"
              $"Beat: {outcome.Beat}\n"
              $"""Ops: {outcome.Ops |> List.map Json.serialize |> String.concat " "}{"\n"}""" ]
    )

    printfn "\nmark 6 sheet: %d answers" answers.Length
| Some reader ->
    let labels =
        File.ReadAllLines reader
        |> Array.filter ((<>) "")
        |> Array.map (fun line -> int (line.Split('\t')[0]), line.Split('\t')[1])
        |> Map.ofArray

    let named = answers |> List.mapi (fun index (name, _) -> name, labels[index + 1])

    for name, some in named |> List.groupBy fst |> List.sort do
        printfn "mark 6, %s: %A of %d" name (some |> List.countBy snd |> List.sort) some.Length
