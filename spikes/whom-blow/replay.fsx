// The blind run's saved answers through this build's step, with no model: what would the world hold after each line now?
// dotnet fsi spikes/whom-blow/replay.fsx <run folder>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Extensions.AI.Abstractions.dll"

open System.IO
open RPGGen.Engine
open RPGGen.Eval

let run = fsi.CommandLineArgs[1]
let engine = Shared.create (Cassette.httpClient (Cassette.Replay(Path.Combine(run, "replies")))) Llm.defaults

let outcomes =
    [ for repeat in 1..3 do
          for item in WhomSet.load (Path.Combine(__SOURCE_DIRECTORY__, "../../evals/whom/blind.json")) do
              (WhomSet.ask engine repeat item).GetAwaiter().GetResult() ]

printfn "%A" (WhomSet.summarise outcomes)
