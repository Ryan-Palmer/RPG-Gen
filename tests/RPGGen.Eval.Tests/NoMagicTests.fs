/// The no-magic question through the pipeline step (#129), with fake odds: no model.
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

    let odds
        (_: Map<string, float> option list -> bool)
        (rule: string)
        (question: string list -> string)
        (_: CancellationToken)
        =
        QuestionPrompts.yesNoOrders |> List.iter (fun order -> asked.Enqueue(rule, question order))
        let answer = Some(Map [ "YES", yes; "NO", no ]), Shared.marker "magiccheck"
        Task.FromResult [ answer; answer ]

    odds, asked

[<Tests>]
let tests =
    testList
        "no-magic question in the pipeline (#129)"
        [ test "a check both orders call magic is refused; the player's words and the Magic line are sent" {
              let world = Fixtures.world "greyhollow-gate"
              let odds, asked = fake 0.05 0.95
              let input = "Hilde punches through the rune door with her bare fist."

              let answered =
                  (SideQuestions.noMagicCheck
                      odds
                      world
                      input
                      [ act "hilde" "punches the door" door ]
                      CancellationToken.None)
                      .Result

              Expect.equal
                  (answered |> List.map (fun (action, _, _) -> action.Kind))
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
                  (SideQuestions.noMagicCheck
                      odds
                      world
                      "Hilde shoves the door while Pip watches and shoots."
                      actions
                      CancellationToken.None)
                      .Result

              Expect.equal (answered |> List.map (fun (action, _, _) -> action)) actions "YES keeps every action"

              Expect.equal
                  (answered |> List.map (fun (_, _, answers) -> answers.IsEmpty))
                  [ false; true; true ]
                  "only the check asked"

              Expect.stringContains (snd (asked.ToArray()[0])) "Action: Hilde shoves the door" "the intent"
          }

          test "an act refused by its intent is played when the player's own line needs no magic (#590)" {
              let world = Fixtures.world "greyhollow-gate"
              let line = "Hilde and Pip lean over the edge and look down into the dark."

              let sense =
                  act "hilde" "sense a magical trace in the dark" (Check("", SkillCheck Arcana, Hard, Normal, None))

              let watch = act "pip" "Pip keeps watch" (NoRoll "watching")

              // The intent needs magic; the line has these odds.
              let settle yes no actions =
                  let put _ (_: string) (question: string list -> string) (_: CancellationToken) =
                      let odds =
                          if (question Mundane.words).Contains $"Action: {line}" then
                              Map [ "YES", yes; "NO", no ]
                          else
                              Map [ "YES", 0.05; "NO", 0.95 ]

                      Task.FromResult(List.replicate 2 (Some odds, Shared.marker "magiccheck"))

                  (SideQuestions.noMagicCheck put world line actions CancellationToken.None).Result
                  |> List.map (fun (action, isFreed, answers) -> action.Kind.IsImpossible, isFreed, answers.Length)

              Expect.equal (settle 0.95 0.05 [ sense; watch ]) [ false, Some true, 4; false, None, 0 ] "let go"
              Expect.equal (settle 0.6 0.4 [ sense; watch ]) [ true, Some false, 4; false, None, 0 ] "unsure: refused"
              Expect.equal (settle 0.05 0.95 [ sense; watch ]) [ true, Some false, 4; false, None, 0 ] "refused"
              // One act was asked by the line already.
              Expect.equal (settle 0.05 0.95 [ sense ]) [ true, None, 2 ] "not asked twice"
          }

          test "a saved outcome from the gate's runs (with a Magic field) still loads" {
              let line =
                  """{"Item":{"Fixture":"compass-beach","Input":"x","Label":"no-roll"},"Repeat":1,"Actions":[],"Rolls":[],"Correct":true,"Seconds":1.0,"Magic":{"Seconds":0.4,"Asked":[]}}"""

              match Json.deserialize<Labelled.Outcome> line with
              | Ok outcome -> Expect.isTrue outcome.Correct "loaded"
              | Error error -> failtest error
          } ]
