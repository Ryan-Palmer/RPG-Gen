/// The picture cast set (#183; docs/evals.md "Picture cast"): the frozen set loads and labels everyone outside the
/// standing party exactly once, the scoring rules, and the name match's numbers on the set (the baseline).
module RPGGen.Eval.Tests.PictureCastTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private items =
    lazy (PictureCast.load (Path.Combine(Program.repoRoot, "evals", "labelled", "cast.json")))

let private stories =
    lazy (PictureCast.stories Program.repoRoot items.Value |> Result.defaultWith failwith)

let private caseOf (item: PictureCast.Item) = PictureCast.case stories.Value item |> Result.defaultWith failwith

let private choice (cast: Character list) : PictureCast.Choice =
    { Cast = cast
      Asked = true
      Answered = true
      Seconds = 0.1 }

[<Tests>]
let tests =
    testList
        "picture cast set"
        [ test "the set loads; every item labels everyone outside the standing party once" {
              let items = items.Value
              Expect.isEmpty (items |> List.collect (PictureCast.problems stories.Value)) "problems"
              Expect.equal (items |> List.filter (PictureCast.isTrap >> not) |> List.length) 127 "natural items"
              Expect.equal (items |> List.filter PictureCast.isTrap |> List.length) 8 "traps"
          }

          test "an unlabelled person or a label for someone absent is a problem" {
              let item = items.Value |> List.find (fun item -> item.Shown = Some [ "chapel-keeper" ])

              let unlabelled = { item with Shown = None }

              let stranger =
                  { item with
                      Absent = Some [ "nobody-here" ] }

              Expect.hasLength (PictureCast.problems stories.Value unlabelled) 1 "unlabelled"
              Expect.hasLength (PictureCast.problems stories.Value stranger) 1 "stranger"
          }

          test "Missed and Wrong count labelled people; Either is never counted" {
              let item =
                  items.Value
                  |> List.find (fun item -> item.Scenario = "bell-trouble" && item.Page = 12 && item.Source = "images")

              let case = caseOf item
              let person id = case.World.Characters[CharacterId id]
              let party = case.World.Party |> List.map (fun id -> case.World.Characters[id])

              let right = PictureCast.outcome case 1 (choice (party @ [ person "customs-official" ]))
              Expect.isTrue right.Right "the official alone is right"

              let wrong =
                  PictureCast.outcome case 1 (choice (party @ [ person "customs-official"; person "city-watchman" ]))

              Expect.equal wrong.Wrong [ "city-watchman" ] "the watchman is wrong"
              let missed = PictureCast.outcome case 1 (choice party)
              Expect.equal missed.Missed [ "customs-official" ] "the official is missed"

              let eitherItem = items.Value |> List.find (fun item -> item.Either = Some [ "shadow-skulker" ])
              let eitherCase = caseOf eitherItem
              let all = PictureCast.outcome eitherCase 1 (choice (Illustrate.outsideParty eitherCase.World))
              Expect.isTrue all.Right "casting an Either person is right"
          }

          test "flips count items whose verdict differs between repeats" {
              let case = caseOf (items.Value |> List.find (fun item -> item.Shown = Some [ "chapel-keeper" ]))
              let party = case.World.Party |> List.map (fun id -> case.World.Characters[id])
              let keeper = case.World.Characters[CharacterId "chapel-keeper"]

              let summary =
                  PictureCast.summarise
                      [ PictureCast.outcome case 1 (choice (party @ [ keeper ]))
                        PictureCast.outcome case 2 (choice party) ]

              Expect.equal summary.Flips 1 "one flip"
              Expect.equal summary.Repeats[1].Natural.Missed 1 "repeat 2 missed the keeper"
          }

          testTask "the name match on the set (the #183 baseline): natural 124 of 127, traps 0 of 8" {
              let cases = items.Value |> List.map caseOf
              let! outcomes = PictureCast.run PictureCast.byName cases 1
              let summary = PictureCast.summarise outcomes
              let repeat = summary.Repeats.Head
              Expect.equal (repeat.Natural.Right, repeat.Natural.Missed, repeat.Natural.Wrong) (124, 1, 2) "natural"
              Expect.equal (repeat.Traps.Right, repeat.Traps.Missed, repeat.Traps.Wrong) (0, 3, 6) "traps"
          }

          testTask "the confirmation set (blind labels) loads, and the name match scores 88 of 99 on it" {
              let confirm =
                  PictureCast.load (Path.Combine(Program.repoRoot, "evals", "labelled", "cast-confirm.json"))

              let confirmStories = PictureCast.stories Program.repoRoot confirm |> Result.defaultWith failwith

              Expect.isEmpty (confirm |> List.collect (PictureCast.problems confirmStories)) "problems"
              Expect.hasLength confirm 99 "items"

              let cases = confirm |> List.map (PictureCast.case confirmStories >> Result.defaultWith failwith)

              let! outcomes = PictureCast.run PictureCast.byName cases 1
              let natural = (PictureCast.summarise outcomes).Repeats.Head.Natural
              Expect.equal (natural.Right, natural.Missed, natural.Wrong) (88, 10, 1) "right, missed, wrong"
          }

          testTask "the question arm runs on the whole set with a canned model: one question per person, both orders" {
              let cases = items.Value |> List.map caseOf

              // YES exactly when the question names someone labelled Shown somewhere in the set.
              let shownNames =
                  cases
                  |> List.collect (fun case ->
                      PictureCast.shown case.Item |> List.map (fun id -> case.World.Characters[id].Name))
                  |> set

              let asked = System.Collections.Concurrent.ConcurrentQueue<string>()

              let odds (_: string) (question: string list -> string) _ =
                  task {
                      let text = question [ "YES"; "NO" ]
                      asked.Enqueue text

                      let yes = shownNames |> Set.exists (fun name -> text.Contains $"Is {name} in this picture?")

                      return [ Some(Map [ "YES", (if yes then 0.9 else 0.1); "NO", (if yes then 0.1 else 0.9) ]) ]
                  }

              let! outcomes = PictureCast.run (PictureCast.asking Pipeline.QuestionOnly odds) cases 1
              let people = cases |> List.sumBy _.Outside.Length
              Expect.equal asked.Count people "one call of the canned odds per person outside the party"

              Expect.isTrue
                  (outcomes
                   |> List.forall (fun (outcome: PictureCast.Outcome) -> outcome.Asked && not outcome.Unanswered))
                  "answered"

              let first = cases.Head

              Expect.stringContains (asked |> Seq.head) $"The shot: {first.Shot}" "the shot is in the question"

              let summary = PictureCast.summarise outcomes
              Expect.equal summary.Repeats.Head.Natural.Missed 0 "every Shown person cast"
          }

          testTask "both: a question that says yes to everyone leaves only the people the shot names" {
              let cases = items.Value |> List.map caseOf

              let odds (_: string) (_: string list -> string) _ =
                  task { return [ Some(Map [ "YES", 0.9; "NO", 0.1 ]) ] }

              for case in cases do
                  let! chosen, _ =
                      Pipeline.castChoice
                          Pipeline.Both
                          odds
                          case.World
                          case.Shot
                          System.Threading.CancellationToken.None

                  Expect.equal chosen (Some(Illustrate.namedOutside case.World case.Shot)) (PictureCast.key case.Item)

              let! outcomes = PictureCast.run (PictureCast.asking Pipeline.Both odds) cases 1
              let summary = PictureCast.summarise outcomes
              Expect.equal summary.Repeats.Head.Natural.Errors 3 "the name match's natural errors"
              Expect.equal summary.Repeats.Head.Traps.Right 0 "the name match's traps"
          }

          testTask "both: a question that says no to everyone leaves nobody outside the party" {
              let cases = items.Value |> List.map caseOf

              let odds (_: string) (_: string list -> string) _ =
                  task { return [ Some(Map [ "YES", 0.1; "NO", 0.9 ]) ] }

              for case in cases do
                  let! chosen, _ =
                      Pipeline.castChoice
                          Pipeline.Both
                          odds
                          case.World
                          case.Shot
                          System.Threading.CancellationToken.None

                  Expect.equal chosen (Some []) (PictureCast.key case.Item)
          }

          testTask "tiebreak: asked only about disagreed people, with everyone else listed; its answer decides them" {
              let cases = items.Value |> List.map caseOf
              let tiebreaks = System.Collections.Concurrent.ConcurrentQueue<string>()
              let isTiebreak (text: string) = text.Contains "better than anyone else here"

              // The question says yes to everyone; the tiebreak says yes only to labelled Shown people.
              let oddsFor (case: PictureCast.Case) (_: string) (question: string list -> string) _ =
                  task {
                      let text = question [ "YES"; "NO" ]

                      let yes =
                          if isTiebreak text then
                              tiebreaks.Enqueue text

                              PictureCast.shown case.Item
                              |> List.exists (fun id ->
                                  text.Contains $"Is {case.World.Characters[id].Name} in this picture?")
                          else
                              true

                      return [ Some(Map [ "YES", (if yes then 0.9 else 0.1); "NO", (if yes then 0.1 else 0.9) ]) ]
                  }

              for case in cases do
                  let named = Illustrate.namedOutside case.World case.Shot
                  let before = tiebreaks.Count

                  let! chosen, _ =
                      Pipeline.castChoice
                          Pipeline.Tiebreak
                          (oddsFor case)
                          case.World
                          case.Shot
                          System.Threading.CancellationToken.None

                  let disputed = case.Outside |> List.filter (fun character -> not (List.contains character.Id named))

                  Expect.equal
                      (tiebreaks.Count - before)
                      disputed.Length
                      $"{PictureCast.key case.Item}: one tiebreak per disagreed person"

                  let expected =
                      case.Outside
                      |> List.map _.Id
                      |> List.filter (fun id ->
                          List.contains id named || List.contains id (PictureCast.shown case.Item))

                  Expect.equal chosen (Some expected) (PictureCast.key case.Item)

              Expect.isTrue
                  (tiebreaks
                   |> Seq.forall (fun text -> text.Contains "Also here:" || text.Contains "Nobody else is here."))
                  "every tiebreak lists the others"
          }

          testTask "tiebreak: with no tiebreak answer the question's answer stands" {
              let cases = items.Value |> List.map caseOf

              let odds (_: string) (question: string list -> string) _ =
                  task {
                      let text = question [ "YES"; "NO" ]

                      if text.Contains "better than anyone else here" then
                          return [ None; None ]
                      else
                          return [ Some(Map [ "YES", 0.9; "NO", 0.1 ]) ]
                  }

              for case in cases do
                  let! chosen, _ =
                      Pipeline.castChoice
                          Pipeline.Tiebreak
                          odds
                          case.World
                          case.Shot
                          System.Threading.CancellationToken.None

                  Expect.equal chosen (Some(case.Outside |> List.map _.Id)) (PictureCast.key case.Item)
          }

          testTask "no odds: the page is unanswered and keeps the name match" {
              let cases = items.Value |> List.filter (PictureCast.isTrap >> not) |> List.map caseOf
              let odds (_: string) (_: string list -> string) _ = task { return [ None; None ] }
              let! outcomes = PictureCast.run (PictureCast.asking Pipeline.QuestionOnly odds) cases 1
              let summary = PictureCast.summarise outcomes
              Expect.equal summary.Repeats.Head.Natural.Unanswered 127 "all unanswered"
              Expect.equal summary.Repeats.Head.Natural.Errors 3 "the name match's errors"
          } ]
