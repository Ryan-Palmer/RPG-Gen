/// The link question (#262, docs/design/chained-checks.md): when it is asked, and how its odds become a link.
module RPGGen.Engine.Tests.LinkQuestionTests

open System.Net
open System.Net.Http
open System.Text.Json
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private world =
    match Setup.opening Samples.compass with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error errors -> failwithf "%A" errors

let private step actor intent kind : PlannedAction =
    { Actor = CharacterId actor
      Intent = intent
      Kind = kind }

let private bump = step "bram" "Bram barges in" (Check("", SkillCheck Athletics, Medium, Normal, None))

let private pick =
    step "mira" "Mira lifts a purse" (Check("", SkillCheck SleightOfHand, Medium, Normal, None))

let private strike = step "mira" "Mira stabs the jar" (Attack(CharacterId "bram", None))

/// `askLinks` against a fake LM Studio that gives the nth question the nth of these words, with this probability.
let private ask (replies: (string * float) list) actions =
    task {
        let queue = System.Collections.Generic.Queue replies

        let handler =
            new ReloadRetryTests.Script(fun _ ->
                let word, odds = queue.Dequeue()

                let token =
                    {| token = word
                       top_logprobs =
                        [| {| token = word; logprob = log odds |}
                           {| token = "APART"
                              logprob = log (1.0 - odds) |} |] |}

                let body = JsonSerializer.Serialize {| choices = [| {| logprobs = {| content = [| token |] |} |} |] |}
                new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(body)))

        let engine = Shared.create (new HttpClient(handler)) Llm.defaults

        let! settled, links, calls =
            SideQuestions.askLinks engine world "the plan" actions CancellationToken.None

        Expect.equal handler.Calls replies.Length "one question per order"
        Expect.hasLength calls replies.Length "each call is recorded"
        return settled, links
    }

[<Tests>]
let tests =
    testList
        "the link question (#262)"
        [ testTask "EASIER and REQUIRES, clear in both orders, make their links" {
              let! (settled: PlannedAction list), (links: LinkedStep list) =
                  ask [ "EASIER", 0.9; "EASIER", 0.8 ] [ bump; pick ]

              Expect.equal
                  links
                  [ { Step = 1
                      After = 0
                      Link = StepLink.Helps } ]
                  "helps"

              Expect.equal settled [ bump; pick ] "the actions stand"

              let! (_: PlannedAction list), (links: LinkedStep list) =
                  ask [ "REQUIRES", 0.9; "REQUIRES", 0.8 ] [ bump; pick ]

              Expect.equal
                  links
                  [ { Step = 1
                      After = 0
                      Link = StepLink.Needs } ]
                  "needs"
          }

          testTask "an answer unclear in one order makes no link, and one step asks nothing" {
              let! (_: PlannedAction list), (links: LinkedStep list) =
                  ask [ "EASIER", 0.9; "EASIER", 0.6 ] [ bump; pick ]

              Expect.isEmpty links "0.6 is under the threshold"
              let! (_: PlannedAction list), (links: LinkedStep list) = ask [] [ bump ]
              Expect.isEmpty links "no question"
          }

          testTask "THING turns the strike into a needed check to hit it" {
              let! (settled: PlannedAction list), (links: LinkedStep list) =
                  ask [ "THING", 0.9; "THING", 0.9 ] [ bump; strike ]

              Expect.equal
                  links
                  [ { Step = 1
                      After = 0
                      Link = StepLink.Needs } ]
                  "needs"

              Expect.isTrue settled[1].Kind.IsCheck "no attack on anyone"
          }

          test "the Resolver's dice say what the link did" {
              let line link before = Slice.rollLine world (Chained(CharacterId "mira", link, before))

              Expect.equal
                  (line StepLink.Helps StepOutcome.Worked)
                  "Mira: the step before worked, so this is easier"
                  "helped"

              Expect.equal
                  (line StepLink.Needs StepOutcome.Failed)
                  "Mira: the step before failed, so this is not tried"
                  "dropped"
          } ]
