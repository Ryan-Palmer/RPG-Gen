/// Slice 3's scorers for side quests (JobChoices, JobDrafts, #272), on answers written by hand. No model, and no line of
/// the set is shown.
module RPGGen.Eval.Tests.JobChoicesTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

let private outcome repeat wanted taken : JobChoices.Outcome =
    { Key = "line"
      Repeat = repeat
      Offered = [ "A"; "B" ]
      Wanted = wanted
      Taken = taken
      Answers = []
      Started = []
      Error = None
      Seconds = 0.0 }

let private passes (marks: JobSets.Mark list) = marks |> List.map _.Passed

let private situations = lazy (JobsCommand.situations ())

let private side =
    lazy
        (let drafts =
            File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "side-drafts.json"))
            |> Json.deserialize<Map<string, SideDraft.Quest>>
            |> Result.defaultWith failwith

         let situation = situations.Value.Head
         let pages = JobDrafts.taken template situation
         let hook = (Evolve.ofPages pages).Hooks.Head
         Expect.wantOk (SideQuests.ofQuest pages hook drafts[situation.Key]) "the hand-written draft passes")

let private draft side calls seconds : JobDrafts.Outcome =
    { Situation = "sit-01"
      Repeat = 1
      Side = side
      Calls = calls
      Error = None
      Seconds = seconds }

[<Tests>]
let tests =
    testList
        "slice 3's scorers (#272)"
        [ test "the choosing set is sound: 24 lines, 12 take one job, 3 take two, 9 take none" {
              let choices = JobsCommand.choices ()
              Expect.equal (JobChoices.problems situations.Value choices) [] "no problems"

              Expect.equal
                  (choices |> List.countBy _.Takes.Length |> List.sort)
                  [ 0, 9; 1, 12; 2, 3 ]
                  "by the number of jobs taken"
          }

          test "J1 fails on a job nobody agreed to, on another job than the one agreed to, and on a failed turn" {
              let good = [ outcome 1 [ "A" ] (Some "A"); outcome 1 [] None ]
              Expect.equal (passes (JobChoices.marks good)) [ true; true ] "all well"

              Expect.equal
                  (passes (JobChoices.marks (outcome 1 [] (Some "B") :: good)))
                  [ false; true ]
                  "none was agreed to"

              Expect.isFalse (JobChoices.marks (outcome 1 [ "A" ] (Some "B") :: good)).Head.Passed "the other one"

              let failed =
                  { outcome 1 [] None with
                      Error = Some "x" }

              Expect.isFalse (JobChoices.marks (failed :: good)).Head.Passed "a failed turn"
              Expect.isFalse (JobChoices.marks []).Head.Passed "nothing played"
          }

          test "J1 fails when the page itself starts a job nobody agreed to, and not on another errand" {
              let begun wanted taken titles =
                  JobChoices.wrong
                      { outcome 1 wanted taken with
                          Started = titles }

              Expect.isTrue (begun [] None [ "a." ]) "under the job's title, whatever the case and marks"
              Expect.isTrue (begun [ "A" ] (Some "A") [ "B" ]) "the other job beside the right one"
              Expect.isFalse (begun [ "A" ] None [ "A" ]) "the one agreed to"
              Expect.isFalse (begun [] None [ "Paint the boat" ]) "an errand of its own"
          }

          test "our own smoke lines are sound" {
              Expect.equal (JobChoices.problems situations.Value (JobChoices.smoke situations.Value)) [] "no problems"
          }

          test "J2 needs the right job on 3 in 4 lines of every repeat; either of two will do" {
              let lines repeat right missed =
                  List.replicate right (outcome repeat [ "A"; "B" ] (Some "B"))
                  @ List.replicate missed (outcome repeat [ "A" ] None)

              Expect.equal (passes (JobChoices.marks (lines 1 12 3 @ lines 2 12 3))) [ true; true ] "12 of 15"
              Expect.equal (passes (JobChoices.marks (lines 1 15 0 @ lines 2 11 4))) [ true; false ] "11 of 15"
          }

          test "the page of several offers says who asks and for what, and never a title" {
              for choice in JobsCommand.choices () do
                  let situation = situations.Value |> List.find (fun situation -> situation.Key = choice.Situation)

                  let page = JobChoices.offered situation choice.Jobs

                  let world =
                      Evolve.ofPages
                          [ JobSets.openingPage
                                template
                                situation
                                [ let world = JobSets.world situation

                                  HooksSeeded(world.PartyLocation, 0, SideQuestSet.hooks world situation choice.Jobs) ] ]

                  Expect.equal
                      (SideQuests.offered world 1 |> List.map _.Title)
                      (choice.Jobs |> List.map _.Title)
                      $"{choice.Key}: every job is on offer, in order"

                  for job in choice.Jobs do
                      Expect.isTrue (page.Contains job.Goal) $"{choice.Key}: the goal"
                      Expect.isFalse (page.Contains job.Title) $"{choice.Key}: no title"
          }

          test "D1 needs 27 of 30 drafts within one retry; D3 a p95 of 30 seconds" {
              let some passed failed seconds =
                  List.replicate passed (draft (Some side.Value) 2 seconds)
                  @ List.replicate failed (draft None 2 seconds)

              Expect.equal (passes (JobDrafts.marks (some 27 3 30.0))) [ true; true ] "27, in 30 s"
              Expect.equal (passes (JobDrafts.marks (some 26 4 10.0))) [ false; true ] "26"
              Expect.equal (passes (JobDrafts.marks (some 30 0 30.1))) [ true; false ] "slow"

              Expect.isFalse
                  (JobDrafts.marks (draft (Some side.Value) 3 1.0 :: some 27 0 1.0)).Head.Passed
                  "a second retry"
          }

          test "a job taken waits for its draft, in every situation" {
              let fresh = JobsCommand.draftSituations ()
              Expect.equal fresh.Length 10 "the last run's set"

              for situation in situations.Value @ fresh do
                  let world = Evolve.ofPages (JobDrafts.taken template situation)
                  let hook = SideQuests.undrafted world 1
                  // No titles in the message: the new set is read by nobody before its run.
                  Expect.isTrue (hook |> Option.exists (fun hook -> hook.Title = situation.Job.Title)) situation.Key
          }

          test "D2's reader gets the job, each part and its clues, and is told of a missing draft" {
              let sheet = JobDrafts.sheet situations.Value [ draft (Some side.Value) 1 1.0 ]

              for beat in side.Value.Beats do
                  Expect.isTrue (sheet.Contains beat.What) "each part"

                  for route in beat.Routes do
                      Expect.isTrue (sheet.Contains route.Text) "each clue"

              Expect.isTrue (sheet.Contains situations.Value.Head.Job.Goal) "the job"
              Expect.isTrue (sheet.Contains "(no draft)") "the others have none"
          } ]
