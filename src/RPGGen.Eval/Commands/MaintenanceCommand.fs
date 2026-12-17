/// The `dump` and `cassette rekey` commands.
module RPGGen.Eval.MaintenanceCommand

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// Rename a cassette's entries to the current key of their recorded requests (after a change to Cassette.key).
let rekey (folder: string) =
    match Cassette.rekey folder with
    | Ok renames ->
        for oldName, newName in renames do
            printfn "%s -> %s" oldName newName

        printfn "%d of %d entries renamed" renames.Length (Directory.GetFiles(folder, "*.json").Length)
        0
    | Error error ->
        eprintfn "rekey failed, nothing renamed: %s" error
        1


/// The sample world after its opening, its state slice, and the model schemas (for prompt experiments).
let dump (folder: string) =
    let events =
        match RPGGen.Core.Setup.opening Samples.compass with
        | Ok events -> events
        | Error errors -> failwithf "%A" errors

    let world = RPGGen.Core.Evolve.fold RPGGen.Core.Evolve.empty events
    let ids = Schema.Ids.ofWorld world
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "slice.txt"), Slice.stateSlice world [])

    File.WriteAllText(
        Path.Combine(folder, "interpretation.schema.json"),
        Schema.forType<RPGGen.Core.Interpretation> ids
    )

    File.WriteAllText(Path.Combine(folder, "resolution.schema.json"), Schema.forType<RPGGen.Core.Resolution> ids)
    File.WriteAllText(Path.Combine(folder, "interpreter.txt"), Prompts.interpreter)

    // The labelled-set fixtures too, one folder each.
    for name in [ "compass-beach"; "bell-steps"; "greyhollow-gate"; "tam-nets" ] do
        let fixtureWorld = Fixtures.world name
        let fixtureFolder = Path.Combine(folder, name)
        Directory.CreateDirectory fixtureFolder |> ignore
        File.WriteAllText(Path.Combine(fixtureFolder, "slice.txt"), Slice.stateSlice fixtureWorld [])

        File.WriteAllText(
            Path.Combine(fixtureFolder, "interpretation.schema.json"),
            Schema.forType<RPGGen.Core.Interpretation>(Schema.Ids.ofWorld fixtureWorld)
        )

    0
