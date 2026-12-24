// #323 mark 7: the heroes of eight "Surprise me" worlds, by the code the wizard uses. Needs LM Studio. Build first.
//   dotnet fsi spikes/fair-mix-323/rolls.fsx
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let lines =
    [ ""; "a heist in a city of canals"; "two heroes snowed in at a mountain inn"; "a cheerful tale about a travelling fair"
      "explorers under a dead volcano"; "a harbour where the tide has stopped"; "a haunted library"; "the last caravan before winter" ]

use http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults

let heroes =
    TaskSeq.ofList lines
    |> TaskSeq.mapAsync (fun line ->
        task {
            let! rolled = TableCalls.rollWorld engine (TablePrompts.rollWorldUser line) CancellationToken.None

            return
                match rolled with
                | Ok world -> world.Party |> List.map (fun hero -> hero.Name, hero.Pronouns)
                | Error error ->
                    printfn "failed: %s" error
                    []
        })
    |> TaskSeq.toListAsync
    |> _.GetAwaiter().GetResult()

for line, party in List.zip lines heroes do
    printfn "%s: %s" line (party |> List.map (fun (name, pronouns) -> $"{name} {pronouns}") |> String.concat ", ")

printfn "%A" (heroes |> List.concat |> List.countBy snd)
