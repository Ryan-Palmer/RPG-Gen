/// The proof writer (#380, docs/design/earned-shown.md), with a fake model: what code refuses, and when it stops.
module RPGGen.Engine.Tests.ProofStepTests

open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core.Proofs
open RPGGen.Engine

let private moment =
    { Truth = "Captain Orne melted the chapel bell down to pay the crew."
      Clues = [ "Flakes of bronze glitter in the ash below the grate." ]
      Genre = "canal city"
      Tone = "wry"
      Place = "Old Foundry"
      Things = [ "Cold Crucible" ]
      Heroes = [ "Mira" ]
      Here = []
      Away = [ "Captain Orne" ]
      Input = "I look around."
      Narration = "The foundry is dark." }

let private proof kind shows =
    { Where = "Cold Crucible"
      Kind = kind
      Shows = shows }

let private good =
    proof Thing "Half a bell, sawn through, lies in the crucible beside a row of new coins."

/// The step with these answers in turn; the odds of YES to whether it shows the truth, and to whether it fits.
let private run (answers: Proof list) shows fits =
    let left = System.Collections.Generic.Queue answers
    let asked = System.Collections.Generic.List<string>()

    let calls: ProofStep.Calls =
        { Write =
            fun _ prompt _ ->
                asked.Add prompt
                Task.FromResult(Ok(left.Dequeue()))
          Odds =
            fun name _ _ _ ->
                let yes = if name = "proofshowscheck" then shows else fits
                Task.FromResult(Some(Map [ "YES", yes; "NO", 1.0 - yes ])) }

    let outcome = (ProofStep.write calls moment CancellationToken.None).GetAwaiter().GetResult()
    outcome, List.ofSeq asked

[<Tests>]
let tests =
    testList
        "a proof (#380)"
        [ test "code refuses a hero, a clue again, the truth stated, and somebody brought in" {
              Expect.isNone (problem moment good) "a good one"

              for kind, shows, why in
                  [ Thing, "Mira sees half a bell in the crucible.", "a hero"
                    Thing, "Flakes of bronze glitter in the ash.", "a clue"
                    Thing, "Captain Orne melted the chapel bell down here.", "the truth"
                    Act, "Captain Orne lowers a bell into the fire.", "somebody who is away"
                    Writing, " ", "nothing" ] do
                  Expect.isSome (problem moment (proof kind shows)) why

              Expect.isNone
                  (problem
                      moment
                      (proof Writing "A bill: \"One chapel bell, melted. Crew paid in full. Captain Orne.\""))
                  "a letter may name who wrote it"
          }

          test "a proof that holds is kept, with one request" {
              let outcome, asked = run [ good ] 0.95 0.95
              Expect.equal outcome.Proof (Some good) "kept"
              Expect.hasLength asked 1 "one request"
          }

          test "a refused proof is asked for once more, told why, and then given up" {
              let outcome, asked = run [ good; good ] 0.4 0.95
              Expect.isNone outcome.Proof "a reader would not know it"
              Expect.hasLength asked 2 "two requests"
              Expect.stringContains asked[1] "a reader would not know the whole truth" "told why"

              let outcome, _ = run [ good; good ] 0.95 0.4
              Expect.isNone outcome.Proof "it does not fit"
          }

          test "nothing there can show it: no second try" {
              let outcome, asked = run [ { good with Where = nowhere } ] 0.95 0.95
              Expect.isNone outcome.Proof "none"
              Expect.hasLength asked 1 "one request"
          }

          test "the schema holds the places" {
              let schema = Schema.proof (places moment)

              for place in [ "Old Foundry"; "Cold Crucible"; nowhere ] do
                  Expect.stringContains schema $"\"{place}\"" place
          } ]
