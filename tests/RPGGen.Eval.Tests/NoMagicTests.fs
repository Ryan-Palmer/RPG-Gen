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

    let odds (rule: string) (question: string list -> string) (_: CancellationToken) =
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
                      world
                      input
                      [ act "hilde" "punches the door" door ]
                      CancellationToken.None)
                      .Result

              Expect.equal
                  (answered |> List.map (fst >> _.Kind))
                  [ Impossible "only magic could do that, and Hilde casts no spell for it" ]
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
                      world
                      "Hilde shoves the door while Pip watches and shoots."
                      actions
                      CancellationToken.None)
                      .Result

              Expect.equal (answered |> List.map fst) actions "YES keeps every action"
              Expect.equal (answered |> List.map (snd >> List.isEmpty)) [ false; true; true ] "only the check asked"
              Expect.stringContains (snd (asked.ToArray()[0])) "Action: Hilde shoves the door" "the intent"
          }

          // docs/design/only-magic.md: the Interpreter's wording added the magic ("pry the pulsing Heart").
          test "a no on one act of several stands only if the player's own words say so too" {
              let world = Fixtures.world "greyhollow-gate"
              let line = "Hilde works the stone loose while Pip watches."

              let actions =
                  [ act "hilde" "Hilde pries the thrumming jewel free" door
                    act "pip" "Pip keeps watch" (NoRoll "watching") ]

              for own, expected in
                  [ 0.95, door; 0.05, Impossible "only magic could do that, and Hilde casts no spell for it" ] do
                  let asked = System.Collections.Concurrent.ConcurrentQueue<string>()

                  let odds (_: string) (question: string list -> string) (_: CancellationToken) =
                      let text = question [ "YES"; "NO" ]
                      asked.Enqueue text
                      let yes = if text.StartsWith "The player wrote:" then own else 0.05
                      let answer = Some(Map [ "YES", yes; "NO", 1.0 - yes ]), Shared.marker "magiccheck"
                      Task.FromResult [ answer; answer ]

                  let answered =
                      (SideQuestions.noMagicCheck odds world world line actions CancellationToken.None).Result

                  Expect.equal (fst answered.Head).Kind expected $"the player's words say yes {own}"
                  Expect.equal (snd answered.Head).Length 4 "both questions, both orders"
                  Expect.stringContains (asked.ToArray()[1]) $"The player wrote: {line}" "the whole line"
                  Expect.stringContains (asked.ToArray()[1]) "all that Hilde does there" "whose part"
          }

          test "a saved outcome from the gate's runs (with a Magic field) still loads" {
              let line =
                  """{"Item":{"Fixture":"compass-beach","Input":"x","Label":"no-roll"},"Repeat":1,"Actions":[],"Rolls":[],"Correct":true,"Seconds":1.0,"Magic":{"Seconds":0.4,"Asked":[]}}"""

              match Json.deserialize<Labelled.Outcome> line with
              | Ok outcome -> Expect.isTrue outcome.Correct "loaded"
              | Error error -> failtest error
          } ]
