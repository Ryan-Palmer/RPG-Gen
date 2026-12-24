/// The guard's per-item check against the real LM Studio, timed (#366): no chat request is sent.
///   dotnet fsi spikes/eval-lanes-366/guard.fsx
#load "../refs.fsx"
open System.Diagnostics
open RPGGen.Eval

let timed name (work: unit -> System.Threading.Tasks.Task<'T>) =
    let clock = Stopwatch.StartNew()
    let result = work().GetAwaiter().GetResult()
    printfn "%s: %.3f s, %A" name clock.Elapsed.TotalSeconds result

timed "lms ps" ModelGuard.read

for mode in ModelGuard.modes do
    for _ in 1..3 do
        timed $"live, {ModelGuard.modeName mode}" (ModelGuard.live mode)
