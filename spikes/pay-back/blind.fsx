// Runs on commit cea0f1d71 (the whole sum) and 56f539b59 (the sum or less) only: both missed their marks and are not in the code.
// `CoinSaid.writtenBack` on typed lines that nobody saw while it was written: he paid 40, and the answer writes 40 back. No model.
//   dotnet fsi spikes/pay-back/blind.fsx <scene> <blind.json | blind-2.json | blind-3.json>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line = { id: string; input: string; kind: string }

let scene = (MechanicsScenes.scene fsi.CommandLineArgs[1]).Page
let start = Evolve.ofPages [ scene ]
let hero = start.Party.Head
let giver = World.present start |> List.find (fun person -> not (List.contains person.Id start.Party) && person.Attitude <> Hostile)

let promise: Promise =
    { Id = PromiseId "job-40"; From = giver.Id; Amount = 40; Item = None; For = "a job"; Made = start.Clock; Open = true }

let paid = { scene with Number = scene.Number + 1; Events = [ PromiseMade promise; PromiseKept promise.Id; GoldChanged(hero, 40) ] }
let pages = [ scene; paid ]
let world = Evolve.ofPages pages
let ops = [ ChangeGold(hero, -40); ChangeGold(giver.Id, 40) ]

let judged =
    [ for line in
          Json.deserialize<Line list> (File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, fsi.CommandLineArgs[2])))
          |> Result.defaultWith (failwithf "%A") do
          let isStopped = not (CoinSaid.writtenBack world pages line.input "" ops |> snd).IsEmpty
          printfn "%s | %s | %s | %s" line.id line.kind (if isStopped then "stopped" else "-") line.input
          line.kind, isStopped ]

for (kind, isStopped), found in judged |> List.countBy id |> List.sort do
    printfn "%s: stopped %b: %d" kind isStopped found
