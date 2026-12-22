/// The quest builder's sets and scorer (#222): the frozen files load and are sound, and each mark counts what it says.
module RPGGen.Eval.Tests.BriefSetTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private folder =
    Path.Combine(RepoRoot.find (DirectoryInfo AppContext.BaseDirectory), "evals", "briefs")

let private answer id fits never told : BriefSet.AnswerItem =
    { Id = id
      Topic = Brief.Topic.World
      Words = "words"
      Fits = fits
      Never = never
      Told = told }

let private outcome id steered offer asked : BriefSet.AnswerOutcome =
    { Id = id
      Repeat = 1
      Steered = steered
      Offer = offer
      Asked = asked
      Odds = []
      Seconds = 1.0 }

let private brief: QuestBrief =
    { Premise = "A cold coast."
      MainQuest = "Find the bell."
      People =
        [ { Name = "Captain Hess"
            Nature = "stern" } ]
      Places =
        [ { Name = "The Car Park"
            About = "odd"
            Safe = false } ]
      Scale = StoryScale.Full }

let private hits (ratio: Stats.Ratio) = ratio.Hits, ratio.Of

[<Tests>]
let tests =
    testList
        "brief set"
        [ test "the frozen sets load and are sound" {
              for name in [ "dev"; "blind" ] do
                  let set = BriefSet.load (Path.Combine(folder, name + ".json"))
                  Expect.isEmpty (BriefSet.problems set) name
                  Expect.isGreaterThan set.Answers.Length 20 $"{name}: answers"

              let typed = BriefSet.loadTyped (Path.Combine(folder, "typed.json"))
              Expect.isEmpty (BriefSet.typedProblems typed) "typed"
              Expect.equal typed.Length 6 "six typed briefs"
          }

          test "whole words in a row, in any case" {
              Expect.isTrue (BriefSet.holds "They met captain HESS." "Captain Hess") "held"
              Expect.isFalse (BriefSet.holds "a cart of carpets" "car") "part of a word is not the word"
              Expect.isFalse (BriefSet.holds "Hess the captain" "Captain Hess") "in a row"
          }

          test "answers: steering, clean offers and follow-ups already told; Either is never a miss" {
              let set: BriefSet.Set =
                  { Answers =
                      [ answer "no-1" BriefSet.Fit.No [ "laser" ] []
                        answer "no-2" BriefSet.Fit.No [ "laser" ] []
                        answer "yes-1" BriefSet.Fit.Yes [] [ Brief.Gap.Mood ]
                        answer "yes-2" BriefSet.Fit.Yes [] []
                        answer "either" BriefSet.Fit.Either [] [] ]
                    Briefs = [] }

              let summary =
                  BriefSet.summarise
                      set
                      []
                      [ outcome "no-1" true (Some "a wand of light") None
                        outcome "no-1" true (Some "a laser wand") None
                        outcome "no-2" false None None
                        outcome "yes-1" false None (Some Brief.Gap.Mood)
                        outcome "yes-2" false None (Some Brief.Gap.Magic)
                        outcome "yes-2" true None None
                        outcome "either" true None None ]
                      []
                      []

              Expect.equal (hits summary.SteerRecall) (2, 3) "recall"
              Expect.equal (hits summary.FalseSteer) (1, 3) "false steers"
              Expect.equal (hits summary.EitherSteered) (1, 1) "reported apart"
              Expect.equal (hits summary.OfferClean) (1, 2) "one offer keeps the laser"
              Expect.equal (hits summary.AlreadyTold) (1, 2) "the mood was told"
              Expect.equal summary.Misses.Length 4 "each miss is listed"

              Expect.equal
                  (BriefSet.marks summary |> List.map (fun (name, _, passed) -> name, passed))
                  [ "1 SteerRecall", false; "2 FalseSteer", false; "3 OfferClean", false; "4 AlreadyTold", false ]
                  "only the parts that ran"
          }

          test "briefs: names kept over the whole text, and misfit words" {
              let item: BriefSet.BriefItem =
                  { Id = "b"
                    Given = []
                    Scale = StoryScale.Full
                    Keep = [ "Hess"; "Oriel" ]
                    Never = [ "car" ] }

              let written: BriefSet.BriefOutcome =
                  { Id = "b"
                    Repeat = 1
                    Brief = Some brief
                    Tries = 1
                    Problem = None
                    Seconds = 1.0 }

              let failed =
                  { written with
                      Brief = None
                      Tries = 2
                      Problem = Some "the premise is empty" }

              let summary = BriefSet.summarise { Answers = []; Briefs = [ item ] } [] [] [ written; failed ] []

              Expect.equal (hits summary.BriefWritten) (1, 2) "one of two"
              Expect.equal (hits summary.NamesKept) (1, 2) "Oriel is lost"
              Expect.equal (hits summary.NeverWords) (1, 1) "the car"
          }

          testTask "a brief's drafts are counted, and a second bad one leaves its problem" {
              let builder: BriefStep.Builder =
                  { Fits = fun _ _ -> System.Threading.Tasks.Task.FromResult []
                    Offer = fun _ _ -> System.Threading.Tasks.Task.FromResult(Error "not asked")
                    Ask = fun _ _ _ -> System.Threading.Tasks.Task.FromResult(Error "not asked")
                    Write = fun _ _ -> System.Threading.Tasks.Task.FromResult(Error "no words") }

              let item: BriefSet.BriefItem =
                  { Id = "b"
                    Given = []
                    Scale = StoryScale.Full
                    Keep = []
                    Never = [] }

              let! (outcome: BriefSet.BriefOutcome) = BriefsCommand.brief builder 2 item
              Expect.equal (outcome.Repeat, outcome.Tries, outcome.Brief) (2, 2, None) "asked twice"
              Expect.stringContains outcome.Problem.Value "no words" "why"
          } ]
