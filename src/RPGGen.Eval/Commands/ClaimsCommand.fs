/// The `claims` command (#582): do the words claim a reward that stands ready, as play asks it, on the lines of
/// `evals/mechanics/claims.json`. `mechanics --sheet claims` plays the same lines as full turns.
module RPGGen.Eval.ClaimsCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Outcome =
    { Id: string
      Kind: string
      Repeat: int
      Odds: Map<string, float> option list
      Verdict: string }

let private verdictName =
    function
    | Some OwedReward.Claimed -> "CLAIM"
    | Some OwedReward.Unclaimed -> "OTHER"
    | None -> "none"

/// The marks of docs/design/asked-and-paid.md: how often each kind of line got each verdict.
let private summary (outcomes: Outcome list) =
    outcomes
    |> List.countBy (fun outcome -> $"{outcome.Kind} judged {outcome.Verdict}")
    |> List.sort
    |> List.map (fun (name, times) -> $"{name}: {times}")

let run (repeats: int) (label: string) =
    match MechanicsSheet.load (Path.Combine(Context.repoRoot, "evals", "mechanics", "claims.json")) with
    | Error errors ->
        errors |> List.iter (eprintfn "%s")
        System.Threading.Tasks.Task.FromResult 2
    | Ok lines ->
        task {
            let! run = SetRun.start "claims" "claims" $"{lines.Length} lines" repeats label

            let! outcomes =
                lines
                |> SetRun.ask run (fun repeat (line: MechanicsSheet.Line) ->
                    task {
                        let page = (MechanicsScenes.scene line.Scene).Page

                        let owed =
                            OwedReward.standing (PlayersView.world [ page ] (Evolve.ofPages [ page ]))
                            |> Option.defaultWith (fun () -> failwith $"{line.Scene}: no reward stands ready")

                        let! answers =
                            ClaimStep.ask run.Engine page.Narration line.Inputs.Head owed CancellationToken.None

                        let odds = answers |> List.map fst

                        let outcome =
                            { Id = line.Id
                              Kind = line.Part
                              Repeat = repeat
                              Odds = odds
                              Verdict = verdictName (OwedReward.verdict odds) }

                        printfn
                            $"r{repeat} {outcome.Id} {outcome.Verdict} %A{odds |> List.map (Option.map Map.toList)}"

                        return outcome
                    })

            return SetRun.finish run (summary outcomes) (summary outcomes)
        }
