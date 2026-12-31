/// Whoever is asked answers (docs/design/people-tell.md): the question before the dice, whom a roll may be spared, and what
/// the page is told after a lost one.
module RPGGen.Engine.Tests.PeopleTellTests

open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private check skill against = Check("why", SkillCheck skill, Medium, Normal, against |> Option.map ObstacleId)

let private act kind : PlannedAction =
    { Actor = mira
      Intent = "asks about the ferry"
      Kind = kind }

let private die: D20 =
    { Faces = [ 12 ]
      Kept = 12
      Modifier = 0
      Total = 12
      Advantage = Normal }

let private rolled skill success = Checked(mira, SkillCheck skill, 15, die, success)

let private asks skill = act (check skill (Some "old-tam"))

let private company = [ world.Characters[tam] ]

/// The pages before, the last of them with these acts and rolls.
let private after actions rolls =
    match List.rev (pages 3) with
    | last :: earlier ->
        List.rev (
            { last with
                Actions = actions
                Rolls = rolls }
            :: earlier
        )
    | [] -> []

/// Who may simply answer, and the questions put.
let private plainWith (world: World) (actions: PlannedAction list) (share: string -> float) =
    let questions = ConcurrentQueue<string>()

    let odds _ _ (question: string) _ (_: CancellationToken) =
        questions.Enqueue question
        let isOpen = share question
        Task.FromResult(Some(Map [ "OPEN", isOpen; "KEEP", 1.0 - isOpen ]), Shared.marker "plaincheck")

    let plain, _ =
        (TruthStep.plain odds world (after [] []) actions "I ask Old Tam who runs the ferry." CancellationToken.None)
            .GetAwaiter()
            .GetResult()

    plain |> List.map _.Id, List.ofSeq questions

[<Tests>]
let tests =
    testList
        "whoever is asked answers (docs/design/people-tell.md)"
        [ test "only a plain Persuasion or Insight check against somebody here may lose its roll" {
              let may (world: World) pages action =
                  Truths.mayBePlain world pages [ world.Characters[tam] ] action |> Option.map _.Id

              let ordinary = after [] []
              Expect.equal (may world ordinary (asks Persuasion)) (Some tam) "a question"
              Expect.equal (may world ordinary (asks Insight)) (Some tam) "or a look at what they say"

              for kind, why in
                  [ check Intimidation (Some "old-tam"), "a threat"
                    check Deception (Some "old-tam"), "a lie"
                    check Persuasion None, "nobody named"
                    check Persuasion (Some "door"), "a thing"
                    Contest(SkillCheck Persuasion, tam, SkillCheck Insight), "a contest" ] do
                  Expect.isNone (may world ordinary (act kind)) why

              let foe =
                  { world with
                      Characters =
                          world.Characters.Add(
                              tam,
                              { world.Characters[tam] with
                                  Attitude = Hostile }
                          ) }

              Expect.isNone (may foe ordinary (asks Persuasion)) "a foe"
              let lost = after [ asks Persuasion ] [ rolled Persuasion false ]
              Expect.isNone (may world lost (asks Persuasion)) "who held out today"
              let won = after [ asks Persuasion ] [ rolled Persuasion true ]
              Expect.isNone (may world won (asks Persuasion)) "who was pressed on the last page"
          }

          test "a sure answer in both orders takes the roll away, any doubt keeps it" {
              let plain, questions = plainWith world [ asks Persuasion ] (fun _ -> 1.0)
              Expect.equal plain [ tam ] "nothing keeps him from it"
              Expect.equal questions.Length 2 "both orders"
              let doubted, questions = plainWith world [ asks Persuasion ] (fun _ -> 0.7)
              Expect.equal (doubted, questions.Length) ([], 1) "one doubt settles it"

              let two =
                  [ asks Persuasion
                    { asks Insight with
                        Intent = "watches him for a lie" } ]

              let kept, _ = plainWith world two (fun question -> if question.Contains "a lie\n" then 0.0 else 1.0)
              Expect.isEmpty kept "one real reason to roll keeps both"
              Expect.equal (plainWith world [ act (NoRoll "talk") ] (fun _ -> 1.0)) ([], []) "no roll, no question"

              let spared = Truths.withPlain world company [ asks Persuasion; asks Intimidation ]
              Expect.isTrue spared[0].Kind.IsNoRoll "the question has no roll"
              Expect.equal spared[1] (asks Intimidation) "the threat keeps its own"
          }

          test "the question holds what the players do not know" {
              let hides =
                  withNotebook
                      { notebook with
                          Secrets =
                              [ { notebook.Secrets.Head with
                                    Truth = "Old Tam sank the ferry"
                                    EarnedOn = None
                                    ToldOn = None } ] }

              let _, questions = plainWith hides [ asks Persuasion ] (fun _ -> 0.0)

              Expect.stringContains
                  questions.Head
                  "The players do not know this, and Old Tam may: Old Tam sank the ferry"
                  "his secret"
          }

          test "words that go for what they hide get the roll back (#444)" {
              let actions = Truths.withPlain world company [ asks Persuasion ]

              let odds _ _ (_: string) _ (_: CancellationToken) =
                  Task.FromResult(Some(Map [ "YES", 1.0; "NO", 0.0 ]), Shared.marker "hidescheck")

              let pressed, _ =
                  (TruthStep.goesFor
                      odds
                      world
                      (after [] [])
                      None
                      actions
                      "I ask Old Tam what he hides."
                      CancellationToken.None)
                      .GetAwaiter()
                      .GetResult()

              Expect.isTrue
                  (match pressed with
                   | Some(TruthStep.Rolls person) -> person.Id = tam
                   | _ -> false)
                  "asked of the act that lost its roll"

              Expect.equal
                  (Truths.withRoll world company.Head [ asks Persuasion ] actions |> List.map (_.Kind.IsNoRoll))
                  [ false ]
                  "and it rolls"
          }

          test "after a lost roll they say that they will not tell; a won one leaves the page as it was" {
              let held actions rolls = Truths.heldOut world actions rolls company.Head
              Expect.isTrue (held [ asks Persuasion ] [ rolled Persuasion false ]) "lost"
              Expect.isFalse (held [ asks Persuasion ] [ rolled Persuasion true ]) "won"

              Expect.isFalse
                  (held [ asks Persuasion; asks Intimidation ] [ rolled Persuasion false; rolled Intimidation true ])
                  "one of two won"

              Expect.isFalse (held [ asks Insight ] [ rolled Insight false ]) "a failed look at them is the hero's own"
              Expect.stringContains (NotebookPrompts.heldOutNote company) "Old Tam [old-tam]" "named"
              Expect.equal (NotebookPrompts.heldOutNote []) "" "nobody, nothing"
          }

          test "a lost roll of the heroes' own decides nothing about the answer" {
              let lost skill = Truths.ownLosses world [ act (check skill None) ] [ rolled skill false ]
              Expect.equal (lost History).Length 1 "what they recall"
              Expect.isEmpty (lost Persuasion) "no talking roll"
              Expect.isEmpty (Truths.ownLosses world [ act (check History None) ] [ rolled History true ]) "won"

              Expect.stringContains
                  (NotebookPrompts.ownLossNote (lost History) company)
                  "- asks about the ferry"
                  "the act"

              Expect.equal (NotebookPrompts.ownLossNote (lost History) []) "" "nobody to ask"
          } ]
