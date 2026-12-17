/// The `cast` command: the picture cast set.
module RPGGen.Eval.CastCommand

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// The picture cast set (#183; docs/evals.md "Picture cast"): today's name match (no model), or with `--tiebreak` the
/// play rule (the cast question, the name match, and the tiebreak question where they disagree) to the loaded model,
/// `--repeats` times. `--set confirm`: the blind confirmation set.
/// `set`: "cast" or "confirm" (the blind confirmation set, docs/evals.md "Tiebreaker"). `ask`: whether the model is
/// asked (the arm is then named "tiebreak").
let run (label: string) (set: string) (ask: bool) (repeats: int) =
    task {
        let setFile = if set = "confirm" then "cast-confirm.json" else "cast.json"

        let items = PictureCast.load (Path.Combine(Context.repoRoot, "evals", "labelled", setFile))

        match PictureCast.stories Context.repoRoot items with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok stories ->
            match items |> List.collect (PictureCast.problems stories) with
            | _ :: _ as problems ->
                problems |> List.iter (eprintfn "%s")
                return 2
            | [] ->
                let cases = items |> List.map (PictureCast.case stories >> Result.defaultWith failwith)

                let runId = RunsRoot.runId label
                let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)

                let! summary =
                    match ask with
                    | true ->
                        task {
                            use http = Cassette.httpClient Cassette.Live
                            let engine = Shared.create http Llm.defaults
                            let! mode = ModelGuard.detect "before the run"
                            let! model = Runner.loadedModel http
                            let odds = SideQuestions.castOdds engine

                            let guarded rule question ct =
                                task {
                                    do! ModelGuard.ensure (ModelGuard.live mode) "before a question"
                                    return! odds rule question ct
                                }

                            printfn
                                "cast run %s: %d items x %d repeats, arm tiebreak; model %A"
                                runId
                                items.Length
                                repeats
                                model

                            let! outcomes = PictureCast.run (PictureCast.asking guarded) cases repeats

                            return
                                PictureCast.write
                                    folder
                                    runId
                                    set
                                    "tiebreak"
                                    (Some(ModelGuard.recorded mode))
                                    (Some model)
                                    outcomes
                        }
                    | false ->
                        task {
                            printfn "cast run %s: %d items, name match" runId items.Length
                            let! outcomes = PictureCast.run PictureCast.byName cases 1
                            return PictureCast.write folder runId set "name" None None outcomes
                        }

                printfn "\n%s" (JsonSerializer.Serialize(summary, Runner.reportOptions))
                printfn "written: %s" folder
                return 0
    }
