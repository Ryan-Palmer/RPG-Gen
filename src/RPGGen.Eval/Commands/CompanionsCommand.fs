/// The `companions` command: the companions sets (#224, CompanionSet) put through the app's own questions.
module RPGGen.Eval.CompanionsCommand

open System
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// The questions' answer for one item, in the labels' words, the least answer mass of any order asked, and the odds of
/// every order asked, in order (saved so a near miss can be told from a clear wrong answer).
let private answer (engine: Shared.Engine) (item: CompanionSet.Item) =
    task {
        let ct = CancellationToken.None

        let! parted = CompanionStep.askParted engine item.Party item.Who item.Beat ct
        let mass = MoveSet.leastMass CompanionCheck.yesNo parted.Odds

        if not (CompanionCheck.isYes parted.Odds) then
            return "stay", mass, parted.Odds
        else
            let! terms = CompanionStep.askTerms engine item.Party item.Who item.Beat ct

            // Play reads unclear terms as a stranger's; here they earn no credit.
            let text =
                CompanionCheck.partingTerms terms.Odds
                |> Option.map _.ToLowerInvariant()
                |> Option.defaultValue "unclear"
                |> fun terms -> $"left:{terms}"

            return text, min mass (MoveSet.leastMass CompanionCheck.terms terms.Odds), parted.Odds @ terms.Odds
    }

/// `companions --set class`: the class play picks for each person who joins, against the classes a fair player accepts.
let private runClasses (repeats: int) (label: string) =
    task {
        let items = CompanionSet.loadClasses (SetRun.labelled "companions-class")
        let! run = SetRun.start "companions" "companions-class" $"{items.Length} people" repeats label

        let! outcomes =
            items
            |> SetRun.ask run (fun repeat item ->
                task {
                    let! pick, _ =
                        CompanionStep.calling
                            run.Engine
                            (CompanionPrompts.callingUser item.Name item.Concept item.Visual item.Description item.Beat)
                            CancellationToken.None

                    let right = CompanionSet.classRight item pick
                    let accept = String.concat "/" item.Accept
                    let answer = pick |> Option.defaultValue "none"
                    printfn "  r%d %s %s -> %s %s" repeat item.Id accept answer (if right then "ok" else "WRONG")

                    return
                        {| Item = item
                           Repeat = repeat
                           Pick = pick |}
                })

        // An item counts once, by its worst repeat, as in the other sets.
        let right =
            outcomes
            |> List.groupBy _.Item
            |> List.map (snd >> List.forall (fun outcome -> CompanionSet.classRight outcome.Item outcome.Pick))

        let accepted = Stats.ratio (right |> List.filter id |> List.length) right.Length
        return SetRun.finish run {| Accepted = accepted |} {| Accepted = Stats.format accepted |}
    }

let private runPages (set: string) (repeats: int) (label: string) =
    let all = CompanionSet.load (SetRun.labelled set)

    SetRun.whenSound (all |> List.collect CompanionSet.problems) (fun () ->
        task {
            // Play asks about companions only: the joining items stay in the files, for the record.
            let items = all |> List.filter _.Companion
            let! run = SetRun.start "companions" set $"{items.Length} items" repeats label

            let! outcomes =
                items
                |> SetRun.ask run (fun repeat item ->
                    task {
                        let started = Diagnostics.Stopwatch.StartNew()
                        let! text, mass, odds = answer run.Engine item
                        let mark = if text = item.Label then "ok" else "WRONG"
                        printfn "  r%d %s %s -> %s %s" repeat item.Id item.Label text mark

                        let outcome: CompanionSet.Outcome =
                            { Item = item
                              Repeat = repeat
                              Answer = text
                              LeastMass = mass
                              Odds = odds
                              Seconds = started.Elapsed.TotalSeconds }

                        return outcome
                    })

            let summary = CompanionSet.summarise outcomes
            let seconds = outcomes |> List.map _.Seconds

            return
                SetRun.finish
                    run
                    summary
                    {| Partings = Stats.format summary.Partings
                       FalsePartings = Stats.format summary.FalsePartings
                       Terms = Stats.format summary.Terms
                       Betrayals = Stats.format summary.Betrayals
                       BetrayalsAsFriends = Stats.format summary.BetrayalsAsFriends
                       LeastMass = summary.LeastMass
                       Wrong = summary.Wrong
                       SecondsP50 = Stats.median seconds
                       SecondsP95 = Stats.percentile 0.95 seconds |}
        })

/// `companions [--set blind|play|class] [--repeats N] --label L`. `set`: the set file's name (CompanionSet.setName).
let run (set: string) (repeats: int) (label: string) =
    if set = "companions-class" then runClasses repeats label else runPages set repeats label
