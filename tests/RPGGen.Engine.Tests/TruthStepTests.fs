/// #507: a truth the party has earned is told when they ask for it. The question with fake odds, the roll it takes away,
/// the note, and the lore that may not give it away.
module RPGGen.Engine.Tests.TruthStepTests

open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private secret truth earned told =
    { notebook.Secrets.Head with
        Truth = truth
        EarnedOn = earned
        ToldOn = told }

let private holding secrets = withNotebook { notebook with Secrets = secrets }

/// Each truth's share of YES; the questions put, in order.
let private ask (world: World) (said: string) (share: string -> float) =
    let questions = System.Collections.Concurrent.ConcurrentQueue<string>()

    let odds _ _ (question: string) _ (_: CancellationToken) =
        questions.Enqueue question
        let yes = share question
        Task.FromResult(Some(Map [ "YES", yes; "NO", 1.0 - yes ]), Shared.marker "askedforcheck")

    let asked, _ =
        (TruthStep.ask odds world (pages 3) None said CancellationToken.None).GetAwaiter().GetResult()

    asked, questions.Count

let private check skill against = Check("why", SkillCheck skill, Medium, Normal, against |> Option.map ObstacleId)

let private act kind : PlannedAction =
    { Actor = mira
      Intent = "act"
      Kind = kind }

[<Tests>]
let tests =
    testList
        "earned truths"
        [ test "only a truth that is earned and untold is asked about, in both orders" {
              let world =
                  holding [ secret "open" None None; secret "told" (Some 1) (Some 2); secret "waits" (Some 2) None ]

              let asked, count = ask world "I ask Old Tam what he saw." (fun _ -> 1.0)
              let asked = Expect.wantSome asked "asked for"
              Expect.equal asked.Truth "waits" "the one that waits"
              Expect.equal (asked.People |> List.map _.Id) [ tam ] "Old Tam tells it"
              Expect.equal count 2 "one truth, two orders"
              Expect.equal (ask world "I ask Old Tam for a net." (fun _ -> 0.1)) (None, 1) "a clear no settles it"
          }

          test "nothing waits, or nobody is there to answer: no question" {
              Expect.equal
                  (ask (holding [ secret "open" None None ]) "I ask Old Tam." (fun _ -> 1.0))
                  (None, 0)
                  "none waits"

              let alone =
                  { holding [ secret "waits" (Some 1) None ] with
                      Characters = world.Characters |> Map.remove tam }

              Expect.equal (ask alone "I ask what this is." (fun _ -> 1.0)) (None, 0) "nobody here"
          }

          test "of two truths asked for, one is told: the surest" {
              let world = holding [ secret "first-truth" (Some 1) None; secret "second-truth" (Some 2) None ]

              let asked, _ =
                  ask world "I ask Old Tam." (fun question -> if question.Contains "first-truth" then 0.95 else 0.85)

              Expect.equal (asked |> Option.map _.Truth) (Some "first-truth") "one a page"
          }

          test "no roll is left on the asking; other acts keep theirs" {
              let teller = world.Characters[tam]
              let asked: Truths.Asked = { Truth = "waits"; People = [ teller ] }

              let kept =
                  [ check Persuasion None
                    check Intimidation (Some "old-tam")
                    Contest(SkillCheck Insight, tam, SkillCheck Deception)
                    check Perception None
                    check Persuasion (Some "someone-else") ]
                  |> List.map act
                  |> Truths.withoutRoll world asked
                  |> List.map _.Kind.IsNoRoll

              Expect.equal kept [ true; true; true; false; false ] "the first three are the asking"
          }

          test "the note names the truth and who tells it; none without one" {
              Expect.equal (NotebookPrompts.askedForNote None) "" "no note"

              let note =
                  NotebookPrompts.askedForNote (
                      Some
                          { Truth = "waits-truth"
                            People = [ world.Characters[tam] ] }
                  )

              Expect.stringContains note "THE PARTY ASKS FOR THIS NOW: waits-truth" "the truth"
              Expect.stringContains note "Old Tam [old-tam]" "who tells it"
          }

          test "lore that copies a waiting truth is left out; other lore stays" {
              let truth = "The ferryman sank his own boat to hide the stolen bell."
              let copy = AddLore "It is said the ferryman sank his own boat one night."
              let other = AddLore "The ferry runs at dawn and at dusk."
              Expect.equal (Truths.withoutLore [ truth ] [ copy; other ]) ([ other ], [ copy ]) "the copy goes"
              Expect.equal (Truths.withoutLore [] [ copy ]) ([ copy ], []) "nothing waits"
          } ]
