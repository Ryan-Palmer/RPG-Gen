// #613 on Gemma, through gpu.sh: does a blow with the body become an attack in a later round, and does every other act stay
// what it was? Rows: kind<TAB>hero id<TAB>line. Writes each question's odds and the order before and after; lines stay in .run.
//   dotnet fsi spikes/kicks-613/live.fsx <in.tsv> <out.tsv>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let source, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let ct = CancellationToken.None
let clock = Diagnostics.Stopwatch.StartNew()

let scene =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> run = "20261227-194048-hunt2-6")
    |> Seq.collect Saved.turns
    |> Seq.find (fun turn -> turn.Story = "brawl/1" && turn.Page.Number = 2)

let world = Evolve.fold scene.Before (Throws.returned scene.Before)
let nameOf id = world.Characters[id].Name

let share answer (odds: Map<string, float> option) =
    odds |> Option.map (fun odds -> $"%.2f{odds |> Map.tryFind answer |> Option.defaultValue 0.0}") |> Option.defaultValue "-"

let kindOf (action: PlannedAction) =
    match action.Kind with
    | Attack(foe, weapon) -> $"""Attack {Id.character foe} {weapon |> Option.map Id.item |> Option.defaultValue "Unarmed"}"""
    | Contest(check, foe, _) -> $"Contest %A{check} {Id.character foe}"
    | kind -> $"%A{kind}".Split('\n')[0]

let told (actions: PlannedAction list) =
    actions |> List.map (fun action -> $"{Id.character action.Actor}: {kindOf action}") |> String.concat " + "

let run index (line: string) =
    let cells = line.TrimEnd('\r').Split '\t'
    let label, actor, input = cells[0], CharacterId cells[1], cells[2]
    let hero = nameOf actor
    let ask agent rule words question orders = (Shared.askClosed engine agent rule words Shared.everyOrder question orders ct).Result |> List.map fst
    let result, _, _ = (Interpret.interpretOrders engine world world.Combat.Value (Interpret.view world scene.Earlier) input ct).Result
    let fist = ask "fistcheck" QuestionPrompts.fistRule AttackChoice.fistWords (QuestionPrompts.fistQuestion input hero) QuestionPrompts.fistOrders
    let strike = ask "strikecheck" QuestionPrompts.strikeRule AttackChoice.strikeWords (QuestionPrompts.strikeQuestion input hero) QuestionPrompts.strikeOrders

    let written, played =
        match result with
        | Ok(actions, Some trace) -> trace.Answer, actions
        | _ -> [], []

    // The contest question on the order as it was written: the shares of OTHER.
    let contest =
        written
        |> List.tryPick (fun action ->
            match action.Kind with
            | Contest(_, foe, _) when action.Actor = actor ->
                let options = QuestionPrompts.contestOptions hero (nameOf foe)
                Some(ask "rulingcheck" QuestionPrompts.contestRule (List.map fst options) (QuestionPrompts.contestQuestion action.Intent hero (nameOf foe)) (QuestionPrompts.rulingOrders options))
            | _ -> None)
        |> Option.defaultValue []

    let cells =
        [ yield string (index + 1)
          yield label
          yield Id.character actor
          yield fist |> List.map (share AttackChoice.Body) |> String.concat " "
          yield strike |> List.map (share AttackChoice.Strike) |> String.concat " "
          yield contest |> List.map (share "OTHER") |> String.concat " "
          yield told written
          yield told played ]

    File.AppendAllText(out, String.Join('\t', cells) + "\n")

File.Delete out
let rows = File.ReadAllLines source |> Array.filter (String.IsNullOrWhiteSpace >> not)
rows |> Array.iteri run
printfn $"{rows.Length} rows, {clock.Elapsed.TotalMinutes:F2} minutes"
