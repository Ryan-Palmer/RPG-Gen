// Of each line of evals/mechanics/spoken.jsonl (and of the four seen shouts): the friend's order as the orders call wrote it and as it
// stands after code's checks and the spoken-to question. Prints ids and kinds. Needs Gemma.
//   dotnet fsi spikes/spoken-to/orders.fsx <times>
#load "../refs.fsx"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line = { Id: string; Kind: string; Scene: string; Friend: string; Line: string }

let times = int fsi.CommandLineArgs[1]
let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults

let shouts =
    match MechanicsSheet.load (Path.Combine("evals", "mechanics", "shouts.json")) with
    | Ok lines ->
        [ for id, friend in [ "shout-b3", "pip"; "shout-b8", "ysolde"; "shout-b11", "lisk"; "shout-b12", "torva" ] do
              let line = lines |> List.find (fun line -> line.Id = id)
              { Id = id; Kind = "seen"; Scene = line.Scene; Friend = friend; Line = line.Inputs.Head } ]
    | Error errors -> failwithf "%A" errors

let lines =
    match Jsonl.read<Line> (Path.Combine("evals", "mechanics", "spoken.jsonl")) with
    | Ok lines -> shouts @ lines
    | Error error -> failwith error

let kind (order: PlannedAction) = (string order.Kind).Split(' ', '(')[0]

for line in lines do
    let fixture = MechanicsScenes.scene line.Scene
    let world = Evolve.ofPages [ fixture.Page ]
    let view = Interpret.view world [ fixture.Page ]

    for time in 1..times do
        let result, _, calls =
            (Interpret.interpretOrders engine world world.Combat.Value view line.Line CancellationToken.None).GetAwaiter().GetResult()

        match result with
        | Error error -> printfn $"{line.Id} {time}: failed, {error}"
        | Ok(orders, trace) ->
            let of' orders = orders |> List.filter (fun order -> Id.character order.Actor = line.Friend) |> List.map kind |> String.concat "+"
            let raw = trace |> Option.map (fun one -> of' one.Answer) |> Option.defaultValue "?"
            let marks = calls |> List.filter (fun call -> (string call).Contains "spokenasked") |> List.length
            printfn $"{line.Kind}\t{line.Id}\t{time}\t{raw}\t{of' orders}\tasked {marks}"
