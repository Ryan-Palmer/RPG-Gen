// #613 on Gemma, through gpu.sh: does a plain blow with the body become an attack, and does every other act stay what it was?
// Rows: kind<TAB>hero id<TAB>line. Writes the kick question's shares and the acts before and after; the lines stay in .run.
//   dotnet fsi spikes/kicks-613/live.fsx <fight|calm> <in.tsv> <out.tsv>     (a later round, or hostile people there and no fight)
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let isFight, source, out = fsi.CommandLineArgs[1] = "fight", fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let ct = CancellationToken.None
let clock = Diagnostics.Stopwatch.StartNew()

let scene =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> run = "20261227-194048-hunt2-6")
    |> Seq.collect Saved.turns
    |> Seq.find (fun turn -> turn.Story = "brawl/1" && turn.Page.Number = (if isFight then 2 else 1))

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
    let actor, input = CharacterId cells[1], cells[2]

    let before, after =
        if isFight then
            match (Interpret.interpretOrders engine world world.Combat.Value (Interpret.view world scene.Earlier) input ct).Result with
            | Ok(actions, Some trace), _, _ -> trace.Answer, actions
            | _ -> [], []
        else
            match (Interpret.interpret engine world (Interpret.view world scene.Earlier) input ct).Result with
            | Ok(actions, trace), _, _ -> trace.Answer, actions
            | _ -> [], []

    let kick =
        (Shared.askClosed engine "kickcheck" QuestionPrompts.fistRule AttackChoice.kickWords Shared.everyOrder (QuestionPrompts.kickQuestion (Cues.outsideQuotes input) (nameOf actor)) QuestionPrompts.kickOrders ct).Result
        |> List.map (fst >> share AttackChoice.Body)

    File.AppendAllText(out, String.Join('\t', [ string (index + 1); cells[0]; cells[1]; String.Join(' ', kick); told before; told after ]) + "\n")

File.Delete out
let rows = File.ReadAllLines source |> Array.filter (String.IsNullOrWhiteSpace >> not)

if fsi.CommandLineArgs.Length <= 4 then
    rows |> Array.iteri run

printfn $"{rows.Length} rows, {clock.Elapsed.TotalMinutes:F2} minutes"
