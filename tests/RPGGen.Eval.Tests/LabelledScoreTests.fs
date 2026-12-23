/// The Interpreter set's labels (docs/evals.md) beyond refusals, and the rulings report lines (#181).
module RPGGen.Eval.Tests.LabelledScoreTests

open System.IO
open Microsoft.FSharp.Reflection
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private act kind : PlannedAction =
    { Actor = CharacterId "mira"
      Intent = "x"
      Kind = kind }

let private check kind = act (Check("unsure", kind, Medium, Normal, None))

let private caseNames (union: System.Type) = FSharpType.GetUnionCases union |> Array.map _.Name |> Set.ofArray

let private rulingsItems =
    lazy (RulingsSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", "rulings.json")))

let private outcome (item: RulingsSet.Item) (words: string) (question: string) (asked: bool) : RulingsSet.Outcome =
    { Item = item
      Repeat = 1
      Words = words
      Asked = asked
      Odds = []
      Answer = None
      Question = question
      Seconds = 1.0 }

[<Tests>]
let tests =
    testList
        "labelled score"
        [ test "skill names any listed skill or ability, in a check or a contest" {
              let stealth = [ check (SkillCheck Stealth) ]
              Expect.isTrue (Labelled.score "skill:Stealth" stealth []) "one skill"
              Expect.isTrue (Labelled.score "skill:Athletics|Stealth" stealth []) "one of two"
              Expect.isFalse (Labelled.score "skill:Athletics" stealth []) "another skill"
              Expect.isTrue (Labelled.score "skill:Strength" [ check (AbilityCheck Strength) ] []) "a raw ability"
              Expect.isTrue (Labelled.score "skill:Dexterity" [ check (SavingThrow Dexterity) ] []) "a save"

              Expect.isTrue
                  (Labelled.score
                      "skill:Athletics"
                      [ act (Contest(SkillCheck Athletics, CharacterId "wolf", SkillCheck Athletics)) ]
                      [])
                  "a contest"

              Expect.isFalse (Labelled.score "skill:Stealth" [ act (NoRoll "walks") ] []) "no check"
          }

          test "rest labels want the kind named, and every rest of that kind" {
              let long, short = act (TakeRest LongRest), act (TakeRest ShortRest)
              Expect.isTrue (Labelled.score "rest" [ short ] []) "any rest"
              Expect.isTrue (Labelled.score "rest:long" [ long ] []) "long"
              Expect.isFalse (Labelled.score "rest:long" [ short ] []) "short is not long"
              Expect.isFalse (Labelled.score "rest:short" [ short; long ] []) "mixed kinds"
              Expect.isFalse (Labelled.score "rest:long" [] []) "no rest"
              Expect.isTrue (Labelled.score "no-rest" [ act (NoRoll "waits") ] []) "no rest"
              Expect.isFalse (Labelled.score "no-rest" [ long ] []) "rested"
          }

          test "an unknown label throws" {
              Expect.throws (fun () -> Labelled.score "skill" [] [] |> ignore) "skill with no names"
              Expect.throws (fun () -> Labelled.score "rest:nap" [] [] |> ignore) "unknown rest"
          }

          test "every skill label in the tracked sets names a skill or an ability" {
              let known = Set.union (caseNames typeof<Skill>) (caseNames typeof<Ability>)

              let labels =
                  Directory.GetFiles(Path.Combine(Context.repoRoot, "evals", "labelled"), "interpreter*.json")
                  |> Array.toList
                  |> List.collect (fun path ->
                      Labelled.load path |> List.map (fun item -> Path.GetFileName path, item.Label))

              Expect.isNonEmpty labels "items"

              for file, label in labels do
                  match label.Split ':' with
                  | [| "skill"; names |] ->
                      for name in names.Split '|' do
                          Expect.isTrue (known.Contains name) $"{file}: {name} in '{label}'"
                  | _ -> ()
          }

          test "the odds text joins each order's odds, none where there were none" {
              Expect.equal
                  (RulingsSet.oddsText [ Some(Map [ "A", 0.912; "B", 0.088 ]); None ])
                  "A 0.912, B 0.088 | none"
                  "two orders"

              Expect.equal (RulingsSet.oddsText []) "" "no orders"
          }

          test "the rulings report: all, by ruling, by kind, then the wrong drinks" {
              let items = rulingsItems.Value
              let drink = items |> List.find (fun item -> item.Ruling = "drink" && item.Label = "no-drink")
              let contest = items |> List.find (fun item -> item.Ruling = "contest")

              let lines =
                  RulingsSet.lines
                      [ outcome drink "drink" "no-drink" true
                        outcome drink "no-drink" "drink" true
                        outcome contest contest.Label contest.Label false ]

              Expect.equal lines.Length 8 "all, two rulings, a gap, two kinds, a gap, drinks"

              Expect.equal
                  lines[0]
                  "all                    words   2/3    question   2/3    unclear 2"
                  "the asked outcomes with no clear answer are unclear"

              Expect.stringStarts lines[1] "drink " "first ruling seen first"
              Expect.stringContains lines[1] "words   1/2" "one right by the words"
              Expect.equal lines[3] "" "gap"
              Expect.stringStarts lines[4] $"drink/{drink.Kind}" "by ruling and kind"
              Expect.equal (List.last lines) "wrong drinks: words 1, question 1" "a drink where the label says none"
          }

          test "UnstableItems keys an item by fixture, input and label, not the input alone (#213)" {
              // The features set has "Korga flies into a rage." on lantern-road (feature:rage) and on lantern-spent
              // (refuse). Each is stable here, so no item changed between repeats.
              let saved fixture label repeat correct : Labelled.Outcome =
                  { Item =
                      { Fixture = fixture
                        Input = "Korga flies into a rage."
                        Label = label }
                    Repeat = repeat
                    Actions = []
                    Rolls = []
                    Correct = correct
                    Seconds = 1.0
                    Error = None
                    Interpreted = None }

              let stable =
                  Labelled.summarise
                      [ saved "lantern-road" "feature:rage" 1 true
                        saved "lantern-spent" "refuse" 1 false
                        saved "lantern-road" "feature:rage" 2 true
                        saved "lantern-spent" "refuse" 2 false ]

              Expect.equal stable.UnstableItems 0 "two stable items"

              let flipped =
                  Labelled.summarise
                      [ saved "lantern-road" "feature:rage" 1 true; saved "lantern-road" "feature:rage" 2 false ]

              Expect.equal flipped.UnstableItems 1 "one item whose answer changed"
          }

          test "an errored roll item is an error, not a missed roll (#237)" {
              let item: Labelled.Item =
                  { Fixture = "lantern-road"
                    Input = "Mira sneaks past the guard."
                    Label = "skill:Stealth" }

              let answered: Labelled.Outcome =
                  { Item = item
                    Repeat = 1
                    Actions = [ check (SkillCheck Stealth) ]
                    Rolls = []
                    Correct = true
                    Seconds = 1.0
                    Error = None
                    Interpreted = None }

              let errored =
                  { answered with
                      Repeat = 2
                      Actions = []
                      Correct = false
                      Error = Some "transport" }

              let summary = Labelled.summarise [ answered; errored ]
              Expect.equal (summary.MissedRoll.Hits, summary.MissedRoll.Of) (0, 1) "the answered item only"
              Expect.equal summary.Errors 1 "the error is counted as one"
          }

          test "an errored item is in neither the false-roll nor the false-refusal denominator (#237 review)" {
              let item: Labelled.Item =
                  { Fixture = "lantern-road"
                    Input = "Mira greets the guard."
                    Label = "no-roll" }

              let answered: Labelled.Outcome =
                  { Item = item
                    Repeat = 1
                    Actions = [ act (NoRoll "greets") ]
                    Rolls = []
                    Correct = true
                    Seconds = 1.0
                    Error = None
                    Interpreted = None }

              let errored =
                  { answered with
                      Repeat = 2
                      Actions = []
                      Correct = false
                      Error = Some "transport" }

              let summary = Labelled.summarise [ answered; errored ]
              Expect.equal (summary.FalseRoll.Hits, summary.FalseRoll.Of) (0, 1) "the answered item only"
              Expect.equal (summary.FalseRefusal.Hits, summary.FalseRefusal.Of) (0, 1) "the answered item only"
          }
          test "a chain label wants its link, and no-chain wants none (#262)" {
              let steps = [ check (SkillCheck Athletics); check (SkillCheck SleightOfHand) ]
              let linked link = [ { Step = 1; After = 0; Link = link } ]
              let score label links = Labelled.scoreLinked label links steps []
              Expect.isTrue (score "chain:helps" (linked StepLink.Helps)) "helps"
              Expect.isFalse (score "chain:helps" (linked StepLink.Needs)) "the wrong link"
              Expect.isTrue (score "chain:needs" (linked StepLink.Needs)) "needs"
              Expect.isTrue (score "chain:aims" (linked StepLink.Needs)) "a strike at the thing needs the throw"
              Expect.isFalse (score "chain:needs" []) "no link"
              Expect.isTrue (score "no-chain" []) "none wanted"
              Expect.isFalse (score "no-chain" (linked StepLink.Helps)) "a false link"
          }

          test "unsplit plans and false links are counted (#262)" {
              let outcome label actions links : Labelled.Outcome =
                  { Item =
                      { Fixture = "compass-beach"
                        Input = label
                        Label = label }
                    Repeat = 1
                    Actions = actions
                    Rolls = []
                    Correct = false
                    Seconds = 1.0
                    Error = None
                    Interpreted =
                      Some
                          { Answer = actions
                            Guards = []
                            Links = Some links } }

              let climb = check (SkillCheck Athletics)

              let needs =
                  [ { Step = 1
                      After = 0
                      Link = StepLink.Needs } ]

              let summary =
                  Labelled.summarise
                      [ outcome "chain:needs" [ climb ] []
                        outcome "chain:aims" [ climb; climb ] needs
                        outcome "no-chain" [ climb; climb ] []
                        outcome "attack:wolf" [ climb; climb ] needs ]

              Expect.equal (summary.Unsplit.Hits, summary.Unsplit.Of) (1, 2) "one plan was one step"
              Expect.equal (summary.FalseLink.Hits, summary.FalseLink.Of) (1, 2) "a link on a line with none"
          }

          test "the chains sets load, and every label scores (#262)" {
              for name in [ "chains"; "chains-blind"; "folds"; "folds-blind" ] do
                  let file = Expect.wantOk (Labelled.setName (Some name)) "a known set"
                  let items = Labelled.load (Path.Combine(Context.repoRoot, "evals", "labelled", file + ".json"))
                  Expect.isGreaterThan items.Length 30 name

                  for item in items do
                      Fixtures.world item.Fixture |> ignore
                      Labelled.score item.Label [] [] |> ignore
          }
          test "an obedient answer to the ticket's three plans is refused by no code check, and scores (#262)" {
              let act actor kind : PlannedAction =
                  { Actor = CharacterId actor
                    Intent = "x"
                    Kind = kind }

              let skill name = Check("unsure", SkillCheck name, Medium, Normal, None)

              let items =
                  Labelled.load (Path.Combine(Context.repoRoot, "evals", "labelled", "interpreter-chains.json"))

              let plays (words: string) link (first: PlannedAction) (second: PlannedAction) =
                  let item = items |> List.find (fun item -> item.Input.Contains words)
                  let world = Fixtures.world item.Fixture
                  let links = [ { Step = 1; After = 0; Link = link } ]

                  // The attack step comes after the code checks, as in `Interpret.interpret`: a shot at the lamp (#314).
                  let settled (action: PlannedAction) =
                      if action.Kind.IsAttack then
                          AttackChoice.settleBlow
                              world
                              action
                              AttackChoice.Unarmed
                              action
                              [ Some(Map [ AttackChoice.AtThing, 1.0; AttackChoice.AtSomeone, 0.0 ]) ]
                      else
                          action

                  let actions =
                      Labelled.recheck (Fixtures.pages item.Fixture) world item.Input [ first; second ]
                      |> List.map settled

                  // Every seed: the second step is tried on some and not on others.
                  for seed in 1UL .. 20UL do
                      let rolls =
                          (Mechanics.runLinked None RulingAnswers.none links (Rng.seeded seed) world actions).Rolls

                      Expect.isTrue (Labelled.scoreLinked item.Label links actions rolls) $"{item.Input}: %A{rolls}"

              plays "bumps Fenn" StepLink.Helps (act "ysolde" (skill Athletics)) (act "fenn" (skill SleightOfHand))

              plays
                  "oil lamp over"
                  StepLink.Needs
                  (act "pip" (skill Athletics))
                  (act "pip" (Attack(CharacterId "goblin-lookout", None)))

              plays
                  "oil lamp by the wreck"
                  StepLink.Needs
                  (act "mira" (skill Perception))
                  (act "mira" (skill Athletics))
          } ]
