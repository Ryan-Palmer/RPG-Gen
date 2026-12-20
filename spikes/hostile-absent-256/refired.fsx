// #256: a saved labelled run's answers that the named-target check refused (refuseAbsent fired), read again from the
// Interpreter's raw answer with this build's code checks (`Labelled.recheck` with the fixture's pages): still refused?
// `labelled-rescore` cannot say, as it reads the saved actions, which already hold the old refusal. A narrower rule
// only takes refusals away, so these answers are the only ones that can change. No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/hostile-absent-256/refired.fsx <run folder> [...]
#load "../refs.fsx"

open System.IO
open RPGGen.Engine
open RPGGen.Eval

for folder in fsi.CommandLineArgs |> Array.skip 1 do
    let outcomes =
        File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
        |> Array.filter (fun line -> line.Trim() <> "")
        |> Array.choose (fun line ->
            match Json.deserialize<Labelled.Outcome> line with
            | Ok outcome -> Some outcome
            | Error _ -> None)
        |> List.ofArray

    printfn "== %s" (Path.GetFileName folder)

    for outcome in outcomes do
        match outcome.Interpreted with
        | Some trace when
            trace.Guards
            |> List.exists (fun verdict -> verdict.Guard.StartsWith "refuseAbsent" && verdict.Fired > 0)
            ->
            let world = Fixtures.world outcome.Item.Fixture
            let pages = Fixtures.pages outcome.Item.Fixture
            let again = Labelled.recheck pages world outcome.Item.Input trace.Answer
            let still = again |> List.exists _.Kind.IsImpossible
            printfn "%s r%d [%s] %s" (if still then "still" else "NOW PASSES") outcome.Repeat outcome.Item.Label outcome.Item.Input
        | _ -> ()
