// #560, part 2: the repaired pages of played stories and pages with a refused order: which orders and why. No model.
//   dotnet fsi spikes/inner-place-560/repairs.fsx <run> [<run>...]
#load "../story-bugs/saved.fsx"
for run in fsi.CommandLineArgs |> Array.tail do
    match RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with
    | Error error -> failwith error
    | Ok found ->
        for story in found do
            for turn in Saved.turns (run, story) do
                let timing key = turn.Page.Timings.TryFind key |> Option.defaultValue 0.0
                if timing "repair" > 0.0 || not turn.Page.Rejected.IsEmpty then
                    printfn "%s p%d repair %.1f, partdropped %.0f" run turn.Page.Number (timing "repair") (timing "partdropped")
                    for one in turn.Page.Rejected do printfn "    refused: %s | %s" ((sprintf "%A" one.Op).Replace("\n", " ") |> fun text -> text[.. min 160 (text.Length - 1)]) (String.concat "; " one.Errors)
