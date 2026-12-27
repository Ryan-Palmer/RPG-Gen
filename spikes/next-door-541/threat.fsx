// #541: the danger step, as play runs it, after the pages of marks.tsv: does it bring the foe in? 3 tries each. Marks: next-door.md.
//   dotnet fsi spikes/next-door-541/threat.fsx dry
//   dotnet fsi spikes/next-door-541/threat.fsx play            (through the GPU queue)
//   dotnet fsi spikes/next-door-541/threat.fsx score <run folder>
#load "../story-bugs/saved.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Net.Http
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let tries = 3
let orFail result = result |> Result.defaultWith (fun error -> failwith $"{error}")

type Case = { Set: string; N: int; Run: string; Story: string; Page: int; Foe: string; Stands: string }
type Row = { Set: string; N: int; Try: int; Came: bool; Threat: float list; Enemy: float list }

let cases =
    File.ReadAllLines "spikes/next-door-541/marks.tsv"
    |> Array.toList
    |> List.tail
    |> List.map (fun line ->
        let cells = line.Split '\t'
        { Set = cells[0]; N = int cells[1]; Run = cells[2]; Story = cells[3]; Page = int cells[4]; Foe = cells[5]
          Stands = if cells[6] = cells[7] then cells[6] else "not settled" })

let turnsOf =
    let read (run: string) = StoryJudge.readStories $"{runs}/{run}" |> orFail |> List.collect (fun story -> Saved.turns (run, story) |> List.ofSeq)
    let cache = Collections.Concurrent.ConcurrentDictionary<string, Saved.Turn list>()
    fun run -> cache.GetOrAdd(run, read)

/// The story up to the page, as the danger step finds it, and the foe's id.
let set (case: Case) =
    let turn = turnsOf case.Run |> List.find (fun turn -> turn.Story = case.Story && turn.Page.Number = case.Page)
    let foe = turn.Page.Events |> List.pick (function CharacterCreated foe when foe.Name = case.Foe -> Some foe.Id | _ -> None)
    turn.Earlier @ [ { turn.Page with Plotted = Some turn.Before.Notebook } ], turn.Before.Notebook, foe

let dry () =
    for (set', about), group in
        cases
        |> List.groupBy (fun case ->
            let pages, _, foe = set case
            case.Set, (match Dangers.question pages with Some(Dangers.Threatens one) when one.Id = foe -> "asked about it" | other -> $"other {other.IsSome}")) do
        printfn $"{set'} {about}: {group.Length} {group |> List.countBy _.Stands}"

let play () =
    let out = Path.Combine(runs, DateTime.Now.ToString "yyyyMMdd-HHmmss" + "-541-threat") |> Directory.CreateDirectory
    let mode = (ModelGuard.detect "before the run").Result
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let engine = Shared.create http Llm.defaults
    let clock = Diagnostics.Stopwatch.StartNew()

    [ for number in 1..tries do for case in cases -> number, case ]
    |> TaskSeq.ofList
    |> TaskSeq.iterAsync (fun (number, case) ->
        task {
            let pages, notebook, foe = set case
            let answers = Collections.Concurrent.ConcurrentQueue<string * float list>()

            let ask (accepted: Map<string, float> option list -> bool) agent rule question =
                task {
                    let! odds = Shared.yesNoOdds engine agent rule question CancellationToken.None
                    let yes = odds |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue 0.0)
                    answers.Enqueue(agent, yes)
                    return accepted odds
                }

            let! _, events = DangerStep.step ask pages notebook
            let odds agent = answers |> Seq.tryPick (fun (name, yes) -> if name = agent then Some yes else None) |> Option.defaultValue []

            let row =
                { Set = case.Set; N = case.N; Try = number; Threat = odds "threatcheck"; Enemy = odds "enemycheck"
                  Came = events |> List.exists (function CharacterMoved(who, _) -> who = foe | _ -> false) }

            File.AppendAllText(Path.Combine(out.FullName, "rows.jsonl"), Json.serialize row + "\n")
        })
    |> _.Wait()

    printfn $"{clock.Elapsed.TotalMinutes:F1} minutes; {out.FullName}"
    (ModelGuard.ensure (ModelGuard.live mode) "after the run (its result is not valid)").Wait()

let score folder =
    let rows = File.ReadLines(Path.Combine(folder, "rows.jsonl")) |> Seq.map (Json.deserialize<Row> >> orFail) |> List.ofSeq
    let came (case: Case) = rows |> List.filter (fun row -> row.Set = case.Set && row.N = case.N && row.Came) |> List.length

    for (set', stands), group in cases |> List.groupBy (fun case -> case.Set, case.Stands) |> List.sort do
        let inside = group |> List.filter (fun case -> came case >= 2)
        printfn $"{set'} {stands}: {inside.Length} of {group.Length} brought in; by tries {group |> List.countBy came}; {inside |> List.map _.N}"

    for case in cases |> List.filter (fun case -> case.Run.EndsWith "161437-hunt-bot" && case.Page = 6) do
        printfn $"the hunt's page 6: {came case} of {tries}"

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "dry" ] -> dry ()
| [ "play" ] -> play ()
| [ "score"; folder ] -> score folder
| _ -> printfn "dry | play | score <run folder>"
