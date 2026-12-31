/// Slice 2's scorers for side quests (JobSets, #272), on answers written by hand. No model, and no line of the set is shown.
module RPGGen.Eval.Tests.JobSetsTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private hub repeat wanted said : JobSets.HubOutcome =
    { Key = "hub"
      Repeat = repeat
      Wanted = wanted
      Said = said
      Odds = [] }

let private hubs repeat right wrong =
    List.replicate right (hub repeat true true) @ List.replicate wrong (hub repeat false true)

let private line agrees : JobSets.Line =
    { Key = "line"
      Situation = "sit-01"
      Input = "words"
      Agrees = agrees
      Why = "" }

let private template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

let private started titles : Result<Page, string> =
    Ok
        { template with
            Events =
                [ for title in titles ->
                      QuestStarted
                          { Id = QuestId title
                            Title = title
                            Goal = "a goal"
                            Notes = []
                            Status = Active } ] }

let private take agrees repeat played = JobSets.takeOutcome (line agrees) repeat "The Lost Bell" 0.0 played

let private passes (marks: JobSets.Mark list) = marks |> List.map _.Passed

let private draft passed : JobSets.DraftOutcome =
    { Opening = "bell"
      Repeat = 1
      Passed = passed
      FirstTry = passed
      Calls = Map.empty
      Notes = []
      Problems = []
      Seconds = 0.0 }

[<Tests>]
let tests =
    testList
        "slice 2's scorers (#272)"
        [ test "the frozen sets are sound: 40 places in two halves, two sets of 24 lines, half of each kind" {
              let hubs, lines = JobsCommand.hubs (), JobsCommand.lines "agree" @ JobsCommand.lines "agree2"
              Expect.equal (JobSets.problems hubs lines (JobsCommand.situations ())) [] "no problems"
              Expect.equal (JobAsksCommand.workCheck "work" ()) 0 "the lines that look for work"
              Expect.equal (JobAsksCommand.workCheck "work-places" ()) 0 "the walks to a place"

              Expect.equal
                  (hubs |> List.countBy (fun hub -> hub.Half, hub.Hub) |> List.sort)
                  [ ("confirm", false), 10; ("confirm", true), 10; ("tune", false), 10; ("tune", true), 10 ]
                  "places"

              Expect.equal (lines |> List.countBy _.Agrees |> List.sort) [ false, 24; true, 24 ] "lines"
          }

          test "one line of a kind may be wrong, however often, and two may not (W1, W2)" {
              let answers wrong : JobSets.HubOutcome list =
                  [ for repeat in 1..3 do
                        for index in 1..20 do
                            { hub repeat true (index > wrong) with
                                Key = $"y{index}" }

                            { hub repeat false false with
                                Key = $"n{index}" } ]

              Expect.equal (JobWork.marks (answers 1) |> List.map _.Passed) [ true; true ] "one"
              Expect.equal (JobWork.marks (answers 2) |> List.map _.Passed) [ false; true ] "two"
          }

          test "H1 needs 18 of 20 on every repeat, not on average" {
              Expect.isTrue (JobSets.hubMark (hubs 1 18 2 @ hubs 2 18 2)).Passed "18 and 18"
              Expect.isFalse (JobSets.hubMark (hubs 1 20 0 @ hubs 2 17 3)).Passed "20 and 17"
              Expect.isFalse (JobSets.hubMark []).Passed "nothing asked"
          }

          test "H2 compares as many drafts, and a tie passes" {
              let some passed failed = List.replicate passed (draft true) @ List.replicate failed (draft false)
              Expect.isTrue (JobSets.draftMark (some 8 1) (some 8 1)).Passed "a tie"
              Expect.isFalse (JobSets.draftMark (some 9 0) (some 8 1)).Passed "one fewer"
              Expect.isFalse (JobSets.draftMark (some 2 1) (some 8 1)).Passed "runs of different sizes"
          }

          test "H2: an opening whose draft fails, or stops before act 1's detail, does not pass" {
              let outcome drafted = JobSets.draftOutcome "bell" 1 Evolve.empty Map.empty [] 0.0 drafted
              Expect.isFalse (outcome (Error "the spine")).Passed "a failed spine"
              Expect.isFalse (outcome (Ok([], None))).Passed "no arc"
          }

          test "a job is taken when the page starts a quest with its title, whatever the case and marks" {
              Expect.isTrue (take true 1 (started [ "the lost bell." ])).Taken "the same words"
              let other = take true 1 (started [ "Find the bell" ])
              Expect.isFalse other.Taken "another title"
              Expect.equal (JobSets.otherTitles [ other ]) [ "line r1" ] "and it is reported"
          }

          test "a job is taken when the step after the page took it" {
              let page = Expect.wantOk (started []) "a page"

              let tied =
                  { page with
                      Arced = Some [ HookTaken(HookKey "h1", QuestId "the-lost-bell", 1) ] }

              Expect.isTrue (take true 1 (Ok tied)).Taken "tied"
          }

          test "A1 allows no wrong yes; A2 needs 3 in 4 on every repeat" {
              let answers repeat yes no wrong =
                  List.replicate yes (hub repeat true true)
                  @ List.replicate no (hub repeat true false)
                  @ List.replicate wrong (hub repeat false true)
                  @ [ hub repeat false false ]

              Expect.equal (passes (JobSets.offerMarks (answers 1 9 2 0 @ answers 2 9 2 0))) [ true; true ] "9 of 11"
              Expect.equal (passes (JobSets.offerMarks (answers 1 11 0 0 @ answers 2 8 3 0))) [ true; false ] "8 of 11"
              Expect.equal (passes (JobSets.offerMarks (answers 1 11 0 1))) [ false; true ] "one wrong yes"
          }

          test "H4 fails on one job taken without agreeing, and on a turn that failed" {
              let agreed = List.replicate 4 (take true 1 (started [ "The Lost Bell" ]))
              let quiet = take false 1 (started [])
              Expect.equal (passes (JobSets.takeMarks (quiet :: agreed))) [ true; true ] "all well"
              let wrong = take false 1 (started [ "The Lost Bell" ])
              Expect.equal (passes (JobSets.takeMarks (wrong :: quiet :: agreed))) [ false; true ] "one taken"
              Expect.equal (passes (JobSets.takeMarks (take false 1 (Error "x") :: agreed))) [ false; true ] "failed"
          }

          test "H5 needs 3 in 4 on every repeat" {
              let agreed repeat taken missed =
                  List.replicate taken (take true repeat (started [ "The Lost Bell" ]))
                  @ List.replicate missed (take true repeat (started []))

              let quiet = take false 1 (started [])
              Expect.equal (passes (JobSets.takeMarks (quiet :: agreed 1 9 3 @ agreed 2 9 3))) [ true; true ] "9 of 12"

              Expect.equal
                  (passes (JobSets.takeMarks (quiet :: agreed 1 12 0 @ agreed 2 8 4)))
                  [ true; false ]
                  "8 of 12"
          }

          test "the page of the offer shows who asks and for what, and never the job's title" {
              for situation in JobsCommand.situations () do
                  let page = JobSets.openingPage template situation []
                  Expect.stringContains page.Narration situation.Job.Goal situation.Key
                  Expect.stringContains page.Narration situation.Job.Holder situation.Key
                  Expect.isFalse (page.Narration.Contains situation.Job.Title) $"{situation.Key}: no title"
                  Expect.isTrue (Evolve.ofPages [ page ]).Arc.IsSome $"{situation.Key}: it has a story"
          } ]
