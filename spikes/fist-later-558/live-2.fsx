// #558's second rule: 40 new lines through the orders call, in the scene of the seen fault. Gemma, through gpu.sh; at most `cap` minutes.
//   dotnet fsi spikes/fist-later-558/live-2.fsx <out.tsv> <cap>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, cap = fsi.CommandLineArgs[1], float fsi.CommandLineArgs[2]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let clock = Diagnostics.Stopwatch.StartNew()

let scene =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> run = "20261227-194048-hunt2-6")
    |> Seq.collect Saved.turns
    |> Seq.find (fun turn -> turn.Story = "brawl/1" && turn.Page.Number = 2)

let world = Evolve.fold scene.Before (Throws.returned scene.Before)
let view = Interpret.view world scene.Earlier
File.Delete out

for index, line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "fresh-2.tsv")) |> Seq.indexed |> Seq.takeWhile (fun _ -> clock.Elapsed.TotalMinutes < cap) do
    let cells = line.TrimEnd('\r').Split '\t'
    let kind, actor, input = cells[0], cells[1], cells[2]
    let result, _, calls = (Interpret.interpretOrders engine world world.Combat.Value view input CancellationToken.None).Result

    let cells =
        match result with
        | Error error -> [ "error"; string error; ""; "" ]
        | Ok(actions, trace) ->
            let answer = trace |> Option.map _.Answer |> Option.defaultValue []
            let own = answer |> List.filter (fun action -> action.Actor = CharacterId actor)
            let asked = own |> List.exists (AttackChoice.mayBeBody world)
            [ FistSet.playedOf actor answer; FistSet.playedOf actor actions; (if asked then "asked" else "-"); own |> List.map (fun action -> $"{action.Intent} {{{action.Kind.GetType().Name}}}") |> String.concat " / " ]

    let times = calls |> List.filter (fun call -> call = Shared.marker "bodymade") |> List.length
    File.AppendAllText(out, String.Join('\t', [ $"h{index + 1:D2}"; kind; actor ] @ cells @ [ string times; input ]).Replace('\n', ' ') + "\n")

printfn $"{clock.Elapsed.TotalMinutes:F2} minutes; {scene.Page.Input}"
