// #613 on Gemma, through gpu.sh: what a kick is before a fight runs, where the usual reader reads it. Only the `blow` rows.
//   dotnet fsi spikes/kicks-613/calm.fsx <in.tsv> <out.tsv>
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
    |> Seq.find (fun turn -> turn.Story = "brawl/1" && turn.Page.Number = 1)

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
    let result, _, _ = (Interpret.interpret engine world (Interpret.view world scene.Earlier) cells[2] ct).Result

    let played =
        match result with
        | Ok(actions, _) -> told actions
        | Error error -> $"failed {error}".Split('\n')[0]

    File.AppendAllText(out, String.Join('\t', [ string (index + 1); cells[1]; played ]) + "\n")

File.Delete out
printfn $"in a fight: {world.Combat.IsSome}; hostile here: %A{World.present world |> List.filter (fun one -> one.Attitude = Hostile) |> List.map (_.Id >> Id.character)}"
if fsi.CommandLineArgs.Length <= 3 then
    let rows = File.ReadAllLines source |> Array.filter _.StartsWith("blow\t")
    rows |> Array.iteri run
    printfn $"{rows.Length} rows, {clock.Elapsed.TotalMinutes:F2} minutes"
