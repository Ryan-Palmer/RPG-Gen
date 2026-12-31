module RPGGen.Eval.Program

open System
open RPGGen.Engine

[<EntryPoint>]
let main argv =
    RPGGen.Core.Cues.keepPatterns ()

    match Cli.plan (List.ofArray argv) with
    | Error failure ->
        eprintfn "ERROR: %s" failure.Problem
        eprintfn "usage:\n%s" failure.Usage
        2
    | Ok start ->
        // Traces to a local viewer only when OTEL_EXPORTER_OTLP_ENDPOINT is set (evals pay nothing otherwise).
        use _tracing =
            match Telemetry.endpointFromEnvironment () with
            | Some endpoint -> Telemetry.export "rpggen-eval" endpoint
            | None ->
                { new IDisposable with
                    member _.Dispose() = () }

        start ()
