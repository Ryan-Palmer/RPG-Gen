/// The `fists` command: the fist sets through the fist question, and played to the attack (FistSet, #543).
module RPGGen.Eval.FistsCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private ask (engine: Shared.Engine) (repeat: int) (item: FistSet.Item) =
    task {
        let ct = CancellationToken.None

        let! isOpen, answers =
            SideQuestions.askFist engine item.Input (FistSet.heroName item) AttackChoice.Open ct

        let! played, isGivenBack =
            task {
                if item.Fixture = "" then
                    return "", false
                else
                    let world, pages = Fixtures.world item.Fixture, Fixtures.pages item.Fixture
                    let! result, _, extra = Interpret.interpret engine world (Interpret.view world pages) item.Input ct

                    match result with
                    | Error _ -> return "error", false
                    | Ok(actions, _) ->
                        let played = FistSet.playedOf item.Actor actions
                        // The marker names no hero: the question alone, which has the same words, says whether it was this one.
                        let isArmed = extra |> List.contains (Shared.marker "fistarmed")
                        return played, isArmed && isOpen && played = "weapon"
            }

        let share (odds: Map<string, float> option) =
            Odds.sharesInEveryOrder AttackChoice.fistWords [ odds ]
            |> Option.map (fun orders -> orders.Head AttackChoice.Open)
            |> Option.defaultValue -1.0

        let outcome: FistSet.Outcome =
            { Id = item.Id
              Kind = item.Kind
              Repeat = repeat
              Open = isOpen
              Shares = answers |> List.map (fst >> share)
              Played = played
              GivenBack = isGivenBack }

        let shares = outcome.Shares |> List.map (fun share -> $"{share:F2}") |> String.concat " "
        let back = if isGivenBack then "(given back)" else ""
        printfn $"  r{repeat} {item.Id} {item.Kind}: OPEN {shares} {played} {back}"
        return outcome
    }

/// `fists --check`: what is wrong with a set, by ids. No model.
let check (set: string) =
    let items = FistSet.load (SetRun.labelled set)
    let problems = FistSet.problems items
    printfn "%s: %A" set (items |> List.countBy (fun item -> item.Kind, item.Fixture))
    problems |> List.iter (printfn "%s")
    if problems.IsEmpty then 0 else 2

/// `fists [--set blind] [--repeats N] --label L`: prints and saves ids and answers, never a line's text; the calls are in
/// the run's `replies` folder.
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = FistSet.load (SetRun.labelled set)
        let replies folder = Cassette.Record(Path.Combine(folder, "replies"))
        let! run = SetRun.startWith replies "fists" set $"{items.Length} lines" repeats label
        let! outcomes = items |> SetRun.ask run (ask run.Engine)
        let summary = FistSet.summarise outcomes
        return SetRun.finish run summary summary
    }
