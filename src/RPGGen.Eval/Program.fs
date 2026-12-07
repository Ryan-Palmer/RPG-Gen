module RPGGen.Eval.Program

open System.IO
open RPGGen.Engine

let repoRoot =
    let rec up (d: DirectoryInfo) =
        if File.Exists(Path.Combine(d.FullName, "RPGGen.slnx")) then d.FullName
        else
            match d.Parent with
            | null -> Directory.GetCurrentDirectory()
            | p -> up p

    up (DirectoryInfo(Directory.GetCurrentDirectory()))

[<EntryPoint>]
let main argv =
    let stories = Path.Combine(repoRoot, "stories")

    match argv |> List.ofArray with
    | [ "probe" ] -> Probe.run().GetAwaiter().GetResult()
    | [ "dump"; folder ] ->
        // The sample world after its opening, its state slice, and the model schemas (for prompt experiments).
        let events =
            match RPGGen.Core.Setup.opening Samples.compass with
            | Ok e -> e
            | Error e -> failwithf "%A" e

        let w = RPGGen.Core.Evolve.fold RPGGen.Core.Evolve.empty events
        let ids = Schema.Ids.ofWorld w
        Directory.CreateDirectory folder |> ignore
        File.WriteAllText(Path.Combine(folder, "slice.txt"), Prompts.stateSlice w [])
        File.WriteAllText(Path.Combine(folder, "interpretation.schema.json"), Schema.forType<RPGGen.Core.Interpretation> ids)
        File.WriteAllText(Path.Combine(folder, "resolution.schema.json"), Schema.forType<RPGGen.Core.Resolution> ids)
        File.WriteAllText(Path.Combine(folder, "interpreter.txt"), Prompts.interpreter)
        0
    | [ "play" ] -> Play.run Cassette.Live stories |> _.GetAwaiter().GetResult()
    | [ "play"; "--record"; folder ] -> Play.run (Cassette.Record folder) stories |> _.GetAwaiter().GetResult()
    | _ ->
        eprintfn "usage: RPGGen.Eval probe | play [--record <cassette folder>]"
        2
