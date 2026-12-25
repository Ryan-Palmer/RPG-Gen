// Runs only on commit 1f36aac3, which holds the question: docs/design/stray-orders.md, section 7.
// #476: the target question alone (`SideQuestions.isOnlyTarget`), on every hero whom a line's spell is cast on. GPU.
//   dotnet fsi --lib:<a build of RPGGen.Eval> spikes/stray-orders-476/only.fsx <set> check            (no model)
//   dotnet fsi --lib:<a build of RPGGen.Eval> spikes/stray-orders-476/only.fsx <set> <label> <repeats>
// <set>: lines (spent, for tuning) or blind (marks T1, T2, T4), a file beside this one.
#r "FSharp.SystemTextJson.dll"
#r "FsToolkit.ErrorHandling.dll"
#r "Microsoft.Extensions.AI.Abstractions.dll"
#r "Microsoft.Extensions.AI.dll"
#r "Microsoft.Agents.AI.Abstractions.dll"
#r "Microsoft.Agents.AI.dll"
#r "OpenAI.dll"
#r "System.ClientModel.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item = { Id: string; Fixture: string; Input: string; Caster: string; Target: string; Acts: bool }
type Outcome = { Item: Item; Repeat: int; Odds: Map<string, float> option list; Dropped: bool; Seconds: float }

let set = fsi.CommandLineArgs[1]

let items =
    use doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, set + ".json")))
    let text (name: string) (entry: JsonElement) = entry.GetProperty(name).GetString() |> string
    let texts (name: string) (entry: JsonElement) = [ for value in entry.GetProperty(name).EnumerateArray() -> value.GetString() |> string ]

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() do
          for target in texts "targets" entry ->
              { Id = text "id" entry
                Fixture = text "fixture" entry
                Input = text "input" entry
                Caster = text "caster" entry
                Target = target
                Acts = List.contains target (texts "acts" entry) } ]

let actors, bare = items |> List.partition _.Acts

let check () =
    let isMember item id = List.contains (CharacterId id) (Fixtures.world item.Fixture).Party
    let faulty = items |> List.filter (fun item -> not (isMember item item.Caster && isMember item item.Target) || item.Caster = item.Target || (Fixtures.world item.Fixture).Combat.IsNone)
    for item in faulty do printfn "faulty: %s %s" item.Id item.Target
    printfn "%d lines; heroes with an act %d, bare targets %d; %d problems" (items |> List.distinctBy _.Id).Length actors.Length bare.Length faulty.Length
    if faulty.IsEmpty then 0 else 1

let ask engine repeat item =
    task {
        let! odds, only, calls = SideQuestions.isOnlyTarget engine (Fixtures.world item.Fixture) item.Input (CharacterId item.Target) CancellationToken.None
        return { Item = item; Repeat = repeat; Odds = odds; Dropped = only; Seconds = calls |> List.sumBy _.Seconds }
    }

let play label repeats =
    task {
        let! run = SetRun.start "only a target" ("476-" + set) $"{items.Length} heroes" repeats label
        let! outcomes = items |> SetRun.ask run (ask run.Engine)

        let judged =
            [ for item, answers in outcomes |> List.groupBy _.Item ->
                  item, (answers |> List.filter _.Dropped |> List.length) * 2 > answers.Length ]

        let dropped which = judged |> List.filter (fun (item, gone) -> item.Acts = which && gone) |> List.length
        let asked = outcomes |> List.filter (fun outcome -> outcome.Odds.Length = 2) |> List.map _.Seconds |> List.sort

        return
            SetRun.finish
                run
                {| ActsDropped = dropped true
                   Acts = actors.Length
                   BareDropped = dropped false
                   Bare = bare.Length
                   Errors = outcomes |> List.filter (_.Odds >> List.exists Option.isNone) |> List.length
                   MedianSecondsOfTwo = (if asked.IsEmpty then 0.0 else asked[asked.Length / 2]) |}
                [ $"T1 {dropped true} of {actors.Length} dropped; T2 {dropped false} of {bare.Length} dropped"
                  for item, gone in judged do
                      if item.Acts = gone then
                          let verdict = if gone then "WRONG" else "missed"
                          $"{verdict} {item.Id} {item.Target} | {item.Input}" ]
    }

match fsi.CommandLineArgs |> Array.toList |> List.skip 2 with
| [ "check" ] -> exit (check ())
| [ label; repeats ] -> exit (play label (int repeats)).Result
| _ -> failwith "<set> check, or <set> <label> <repeats>"
