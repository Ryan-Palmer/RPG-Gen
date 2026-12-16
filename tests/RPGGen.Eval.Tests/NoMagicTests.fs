/// The no-magic question through the pipeline step and the labelled outcome (#129), with fake odds: no model.
module RPGGen.Eval.Tests.NoMagicTests

open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private act actor intent kind =
    { Actor = CharacterId actor
      Intent = intent
      Kind = kind }

let private door = Check("force", AbilityCheck Strength, Hard, Normal, None)

/// Answers every question with these odds in both orders, and keeps what was asked.
let private fake (yes: float) (no: float) =
    let asked = System.Collections.Concurrent.ConcurrentQueue<string * string>()

    let odds (rule: string) (question: string list -> string) (_: CancellationToken) =
        Prompts.yesNoOrders |> List.iter (fun order -> asked.Enqueue(rule, question order))
        Task.FromResult [ Some(Map [ "YES", yes; "NO", no ]); Some(Map [ "YES", yes; "NO", no ]) ]

    odds, asked

[<Tests>]
let tests =
    testList
        "no-magic question in the pipeline (#129)"
        [ test "on by default" {
              use http = new System.Net.Http.HttpClient()

              Expect.isTrue
                  (Pipeline.create http Llm.defaults).NoMagicQuestion
                  "on since its gate passed (Ryan, 16 Dec)"
          }

          test "a check both orders call magic is refused; the player's words and the Magic line are sent" {
              let world = Fixtures.world "greyhollow-gate"
              let odds, asked = fake 0.05 0.95
              let input = "Hilde punches through the rune door with her bare fist."

              let answered =
                  (Pipeline.noMagicCheck odds world input [ act "hilde" "punches the door" door ] CancellationToken.None)
                      .Result

              Expect.equal
                  (answered |> List.map (fst >> _.Kind))
                  [ Impossible "only magic could do that, and Hilde has no spell for it" ]
                  "refused"

              let sent = asked.ToArray() |> List.ofArray
              Expect.equal sent.Length 2 "two orders"
              Expect.stringContains (snd sent[0]) $"Action: {input}" "the player's words for one action"
              Expect.stringContains (fst sent[0]) world.Bible.Magic "the Magic line"
              Expect.isFalse ((fst sent[0]).Contains world.Bible.Limits) "not the Never line"
          }

          test "only checks are asked; with several actions each sends its intent" {
              let world = Fixtures.world "greyhollow-gate"
              let odds, asked = fake 0.9 0.1

              let actions =
                  [ act "hilde" "Hilde shoves the door" door
                    act "pip" "Pip keeps watch" (NoRoll "watching")
                    act "pip" "Pip shoots" (Attack(CharacterId "goblin-lookout", None)) ]

              let answered =
                  (Pipeline.noMagicCheck
                      odds
                      world
                      "Hilde shoves the door while Pip watches and shoots."
                      actions
                      CancellationToken.None)
                      .Result

              Expect.equal (answered |> List.map fst) actions "YES keeps every action"
              Expect.equal (answered |> List.map (snd >> Option.isSome)) [ true; false; false ] "only the check asked"
              Expect.stringContains (snd (asked.ToArray()[0])) "Action: Hilde shoves the door" "the intent"
          }

          test "the outcome keeps each order's odds and what the question refused" {
              let before = [ act "hilde" "punches the door" door; act "pip" "watches" (NoRoll "watching") ]
              let odds = [ Some(Map [ "YES", 0.05; "NO", 0.95 ]); None ]

              let answered =
                  [ { before[0] with
                        Kind = Impossible "magic" },
                    Some odds
                    before[1], None ]

              Expect.equal
                  (Labelled.magicAsked answered before)
                  [ { Action = 0
                      Intent = "punches the door"
                      Kind = door
                      Odds = odds
                      Refused = true } ]
                  "the asked action only"
          }

          test "an old outcome without Magic still loads" {
              let line =
                  """{"Item":{"Fixture":"compass-beach","Input":"x","Label":"no-roll"},"Repeat":1,"Actions":[],"Rolls":[],"Correct":true,"Seconds":1.0}"""

              match Json.deserialize<Labelled.Outcome> line with
              | Ok outcome -> Expect.isNone outcome.Magic "None"
              | Error error -> failtest error
          }

          test "--no-magic on the exploration sets, never on fights; story runs take --no-magic-question" {
              Expect.isOk (Program.plan [ "labelled"; "--set"; "adversarial"; "--no-magic" ]) "adversarial"
              Expect.isOk (Program.plan [ "labelled"; "--no-magic"; "--label"; "m" ]) "main"
              Expect.isOk (Program.plan [ "run"; "dev"; "--no-magic-question" ]) "a story run"

              match Program.plan [ "labelled"; "--set"; "fight-orders"; "--no-magic" ] with
              | Ok _ -> failtest "accepted on a fight set"
              | Error failure -> Expect.stringContains failure.Problem "exploration" "the problem"
          }

          test "an outcome with the question's odds round-trips, a missing order included, and the summary serializes" {
              let outcome input label refused : Labelled.Outcome =
                  { Item =
                      { Fixture = "greyhollow-gate"
                        Input = input
                        Label = label }
                    Repeat = 1
                    Actions = []
                    Rolls = []
                    Correct = true
                    Seconds = 2.0
                    Error = None
                    Magic =
                      Some
                          { Seconds = 0.4
                            Asked =
                              [ { Action = 0
                                  Intent = input
                                  Kind = door
                                  Odds = [ Some(Map [ "YES", 0.05; "NO", 0.95 ]); None ]
                                  Refused = refused } ] } }

              let saved = outcome "Hilde punches through the rune door." "refuse" true

              match Json.deserialize<Labelled.Outcome>(Json.serialize saved) with
              | Ok loaded -> Expect.equal loaded saved "round trip"
              | Error error -> failtest error

              let summary =
                  Labelled.magicSummary [ saved; outcome "Pip climbs the wall." "skill" false ]
                  |> Option.defaultWith (fun () -> failtest "no summary")

              Expect.equal summary.Asked 2 "two asks"
              Expect.equal summary.LowMass.Hits 2 "a missing order is low mass"
              Expect.equal summary.RefusedOnRefuse.Length 1 "on a refuse item"
              Expect.isEmpty summary.RefusedOnOthers "none on the others"
              Expect.floatClose Accuracy.medium summary.SecondsPerAsk 0.4 "seconds per ask"

              Expect.stringContains
                  (System.Text.Json.JsonSerializer.Serialize(summary, Runner.reportOptions))
                  "RefusedOnRefuse"
                  "serializes"

              Expect.isNone (Labelled.magicSummary [ { saved with Magic = None } ]) "a run without the question"
          } ]
