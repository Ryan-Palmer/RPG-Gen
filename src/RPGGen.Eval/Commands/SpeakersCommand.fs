/// The `speakers` command: who speaks each quote.
module RPGGen.Eval.SpeakersCommand

open System.IO
open RPGGen.Engine

/// Ask the loaded model the speaker question on `evals/speakers/<set>.jsonl` (#46), `repeats` times. `check`: only
/// check the set's labels (no model).
let run (label: string) (set: string) (check: bool) (repeats: int) =
    task {
        let path = Path.Combine(Context.repoRoot, "evals", "speakers", $"{set}.jsonl")

        if not (File.Exists path) then
            eprintfn "no speaker set at %s" path
            return 2
        else
            let items = SpeakerSet.load path

            match items |> List.collect SpeakerSet.problems with
            | _ :: _ as problems ->
                problems |> List.iter (eprintfn "%s")
                return 2
            | [] when check ->
                printfn "%d pages, %d quotes: labels fit" items.Length (items |> List.sumBy _.Speakers.Length)
                return 0
            | [] ->
                let runId = RunsRoot.runId label
                let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
                use http = Cassette.httpClient Cassette.Live
                let engine = Shared.create http Llm.defaults
                let! mode = ModelGuard.detect "before the run"
                let! model = Runner.loadedModel http
                let odds = SideQuestions.speakerOdds engine

                let guarded rule question answers ct =
                    task {
                        do! ModelGuard.ensure (ModelGuard.live mode) "before a question"
                        return! odds rule question answers ct
                    }

                printfn "speakers run %s: %d pages x %d repeats; model %A" runId items.Length repeats model
                let! outcomes = SpeakerSet.run guarded items repeats

                for outcome in outcomes do
                    if SpeakerSet.wrongVoice outcome || outcome.Given <> outcome.Label && outcome.Label <> "either" then
                        printfn
                            "r%d %s: %s, given %s: %s"
                            outcome.Repeat
                            outcome.Source
                            outcome.Label
                            outcome.Given
                            outcome.Quote

                for tally in SpeakerSet.write folder runId set (ModelGuard.recorded mode) model outcomes do
                    printfn
                        "repeat %d: WrongVoice %d of %d (of %d asked about), RightVoice %d of %d, unanswered %d"
                        tally.Repeat
                        tally.WrongVoice
                        tally.Judged
                        tally.Asked
                        tally.RightVoice
                        tally.Theirs
                        tally.Unanswered

                printfn "written: %s" folder
                return 0
    }
