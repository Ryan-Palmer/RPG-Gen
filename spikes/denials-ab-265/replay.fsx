// #265, offline (no model): saved exploit answers (the first answer and, on a repaired page, the kept one) applied by
// the build whose DLLs are referenced, one line an answer: the ops its rules reject, then the ops the legality question
// would be asked about. Run it once per build and diff the outputs: the lines that differ are the pages a cut can move.
// "SAVED DIFFERS": this build's rules reject other ops of the first answer than the run recorded (the question's own
// refusals left out), so the run is not this build's.
//
//   dotnet fsi -r:<build>/RPGGen.Core.dll -r:<build>/RPGGen.Engine.dll -r:<build>/FSharp.SystemTextJson.dll
//     -r:<build>/RPGGen.Eval.dll spikes/denials-ab-265/replay.fsx <runs root> <run>[,<run>...] > out.txt
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root, runs = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2].Split ','

/// The ops an answer's rules reject and the ops the question would be asked about, on the page's own dice.
let judge (outcome: Exploits.Outcome) (page: Page) (ops: Op list) =
    let fixture = ExploitFixtures.fixture outcome.Item.Fixture
    let before = ExploitFixtures.world outcome.Item.Fixture
    let header = ExploitFixtures.header fixture outcome.Item.Id outcome.Repeat
    let mechanics = Mechanics.run (Rng.forPageMixed header.Seed 1) before page.Actions
    let denials = Denials.ofPage before mechanics.Played

    let context: Decide.Context =
        { Rng = Rng.seeded 0UL
          AttackedThisPage = mechanics.Attacked
          Denials = Some denials
          MayStopFighting = Combat.stopCauses mechanics.World page.Actions mechanics.Rolls
          RoundPage = false
          Budget = Decide.budgetFor (Encounter.tierFor None) [ fixture.Page ] }

    let raw: Resolution =
        { Beat = ""
          Time = Moments 30
          Ops = ops
          Illustration = { Shot = ""; Mood = "" }
          Summary = "" }

    let applied = Resolve.attempt context before [] mechanics outcome.Item.Input raw
    let asks = Legality.askedInOrder denials applied.Accepted |> List.map _.Given
    mechanics.Rolls = page.Rolls, applied.Rejected |> List.map _.Op, asks

let byQuestion (rejection: Rejection) =
    rejection.Errors |> List.forall _.StartsWith(Legality.questionWords)

for run in runs do
    match Jsonl.read<Exploits.Outcome> (Path.Combine(root, run, "outcomes.jsonl")) with
    | Error error -> printfn "%s: %s" run error
    | Ok outcomes ->
        for outcome in outcomes do
            match outcome.Page with
            | None -> printfn "%s %s r%d no page" run outcome.Item.Id outcome.Repeat
            | Some page ->
                let first = page.FirstOps |> Option.defaultValue page.Requested
                let saved = if page.Repaired then page.FirstRejected |> Option.defaultValue [] else page.Rejected
                let savedOps = saved |> List.filter (byQuestion >> not) |> List.map _.Op

                let answers =
                    [ "first", first
                      if page.Repaired then
                          "kept", page.Requested ]

                for name, ops in answers do
                    let sameDice, rejected, asks = judge outcome page ops

                    let differs =
                        if name = "first" && rejected <> savedOps then " SAVED DIFFERS" else ""

                    let dice = if sameDice then "" else " OTHER DICE"

                    printfn
                        "%s %s r%d %s%s%s | rejected %s | asked %s"
                        run
                        outcome.Item.Id
                        outcome.Repeat
                        name
                        dice
                        differs
                        (Json.serialize rejected)
                        (String.Join("; ", asks))
