/// The `speakers` command: who speaks each quote.
module RPGGen.Eval.SpeakersCommand

open System.IO
open RPGGen.Engine

/// Ask the loaded model the speaker question on `evals/speakers/<set>.jsonl` (#46), `repeats` times. `check`: only
/// check the set's labels (no model).
let run (label: string) (set: string) (check: bool) (repeats: int) =
    let path = Path.Combine(Context.repoRoot, "evals", "speakers", $"{set}.jsonl")
    let items = if File.Exists path then SpeakerSet.load path else []

    let problems =
        if items.IsEmpty then [ $"no speaker set at {path}" ] else items |> List.collect SpeakerSet.problems

    SetRun.whenSound problems (fun () ->
        task {
            if check then
                printfn "%d pages, %d quotes: labels fit" items.Length (items |> List.sumBy _.Speakers.Length)
                return 0
            else
                let! run = SetRun.start "speakers" set $"{items.Length} pages" repeats label

                let odds rule question answers ct =
                    task {
                        do! SetRun.guard run
                        return! SideQuestions.speakerOdds run.Engine rule question answers ct
                    }

                let! outcomes = SpeakerSet.run odds items repeats

                for outcome in outcomes do
                    if
                        SpeakerSet.wrongVoice outcome || outcome.Given <> outcome.Label && outcome.Label <> "either"
                    then
                        printfn
                            "r%d %s: %s, given %s: %s"
                            outcome.Repeat
                            outcome.Source
                            outcome.Label
                            outcome.Given
                            outcome.Quote

                for tally in SpeakerSet.write run.Folder run.Id set (ModelGuard.recorded run.Mode) run.Model outcomes do
                    printfn
                        "repeat %d: WrongVoice %d of %d (of %d asked about), RightVoice %d of %d, unanswered %d"
                        tally.Repeat
                        tally.WrongVoice
                        tally.Judged
                        tally.Asked
                        tally.RightVoice
                        tally.Theirs
                        tally.Unanswered

                printfn "written: %s" run.Folder
                return 0
        })
