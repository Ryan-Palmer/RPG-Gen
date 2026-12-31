// What the orders call writes for each line of evals/mechanics/shouts.json: the kinds of the hero's own orders, as code has them after
// its checks. Prints ids and kinds. Needs Gemma.
//   dotnet fsi spikes/shout-strike/orders.fsx <times>
#load "../refs.fsx"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let times = int fsi.CommandLineArgs[1]
let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults

let lines =
    match MechanicsSheet.load (Path.Combine("evals", "mechanics", "shouts.json")) with
    | Ok lines -> lines
    | Error errors -> failwithf "%A" errors

let kind (order: PlannedAction) =
    match order.Kind with
    | Attack _ -> "Attack"
    | NoRoll _ -> "Talk"
    | Check(_, check, _, _, _) -> $"Check {check}"
    | Contest(check, _, _) -> $"Contest {check}"
    | Cast(spell, _) -> $"Cast {Id.spell spell}"
    | Impossible why -> $"Impossible ({why})"
    | other -> (string other).Split(' ', '(')[0]

for line in lines do
    let fixture = MechanicsScenes.scene line.Scene
    let world = Evolve.ofPages [ fixture.Page ]
    let view = Interpret.view world [ fixture.Page ]

    for time in 1..times do
        let result, _, _ =
            (Interpret.interpretOrders engine world world.Combat.Value view line.Inputs.Head CancellationToken.None)
                .GetAwaiter()
                .GetResult()

        match result with
        | Error error -> printfn $"{line.Id} {time}: failed, {error}"
        | Ok(orders, _) ->
            let told = orders |> List.map (fun order -> $"{Id.character order.Actor}: {kind order}") |> String.concat " > "
            printfn $"{line.Id} {time}: {told}"
