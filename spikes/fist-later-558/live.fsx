// #558's test: the fist question in later rounds. Gemma, through gpu.sh; at most `cap` minutes.
//   dotnet fsi spikes/fist-later-558/live.fsx <out.tsv> <cap> [check]     (check: the sizes, no model)
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, cap = fsi.CommandLineArgs[1], float fsi.CommandLineArgs[2]
let isCheck = fsi.CommandLineArgs.Length > 3
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let ct = CancellationToken.None
let clock = Diagnostics.Stopwatch.StartNew()
let within items = items |> Seq.takeWhile (fun _ -> clock.Elapsed.TotalMinutes < cap)
let write (cells: string list) = File.AppendAllText(out, String.Join('\t', cells |> List.map _.Replace('\t', ' ').Replace('\n', ' ')) + "\n")
let clean (odds: Map<string, float> option) = odds |> Option.map (fun odds -> $"%.2f{odds |> Map.tryFind AttackChoice.Body |> Option.defaultValue 0.0}") |> Option.defaultValue "-"

let ask part id input hero =
    let isBody, answers = (SideQuestions.askFist engine input hero AttackChoice.Body ct).Result
    write [ part; id; (if isBody then "BODY" else "-"); answers |> List.map (fst >> clean) |> String.concat " "; hero; input ]

let turns =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> run >= "20261222" && run < "20261227-2000")
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)
    |> Seq.filter (fun turn -> turn.Page.Round.IsSome && turn.Before.Combat.IsSome && turn.Page.Interpreted.IsSome)
    |> List.ofSeq

// 1. #543's body lines, the question alone.
let old =
    [ for set in [ "fists"; "fists-blind" ] do
        for item in FistSet.load $"{__SOURCE_DIRECTORY__}/../../evals/labelled/{set}.json" do
            if item.Kind = "body" then set, item ]
// 2. The fresh lines. The body ones go through the orders call of the scene they were written for.
let fresh = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "fresh.tsv")) |> Array.mapi (fun index line -> $"f{index + 1:D2}", line.TrimEnd('\r').Split '\t') |> List.ofArray
let scene = turns |> List.find (fun turn -> turn.Run = "20261227-194048-hunt2-6" && turn.Story = "brawl/1" && turn.Page.Number = 2)
// 3. Every saved blow with a thing in a later round, once for each line and hero.
let saved =
    [ for turn in turns do
        for action in turn.Page.Actions do
            match action.Kind with
            | Attack(_, Some thing) when AttackChoice.asks turn.Before action -> turn, action, thing
            | _ -> () ]
    |> List.distinctBy (fun (turn, action, _) -> turn.Page.Input, action.Actor)

printfn $"old {old.Length}, fresh {fresh.Length}, saved {saved.Length}; the scene: {scene.Page.Input}"

if not isCheck then
    File.Delete out
    for set, item in within old do ask set item.Id item.Input (FistSet.heroName item)

    let world = Evolve.fold scene.Before (Throws.returned scene.Before)
    let view = Interpret.view world scene.Earlier
    for id, cells in within fresh do
        let kind, actor, input = cells[0], cells[1], cells[2]
        ask $"fresh-{kind}" id input world.Characters[CharacterId actor].Name
        if kind = "body" then
            let result, _, calls = (Interpret.interpretOrders engine world world.Combat.Value view input ct).Result
            let made = result |> Result.map (fun (actions, _) -> FistSet.playedOf actor actions) |> Result.defaultValue "error"
            let written = result |> Result.toOption |> Option.bind snd |> Option.map (fun trace -> FistSet.playedOf actor trace.Answer) |> Option.defaultValue "-"
            let times = calls |> List.filter (fun call -> call = Shared.marker "bodymade") |> List.length
            write [ "played"; id; made; $"order {written}, changed {times}"; actor; input ]
    printfn $"{clock.Elapsed.TotalMinutes:F2} minutes before the saved lines"

    for turn, action, thing in within saved do
        ask "saved" $"{turn.Run}|{turn.Story}|{turn.Page.Number}|{Id.item thing}" turn.Page.Input turn.Before.Characters[action.Actor].Name
    printfn $"{clock.Elapsed.TotalMinutes:F2} minutes"
