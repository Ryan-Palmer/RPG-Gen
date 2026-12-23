/// The stalled-scene metric (#122; docs/evals.md "Stalled scenes"), on hand-built pages after the compass opening.
module RPGGen.Eval.Tests.StallTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private page number events narration : Page =
    { Number = number
      Input = "We wait and look around."
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = ""
      Summary = ""
      Narration = narration
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private opening =
    lazy
        (Setup.opening Samples.compass
         |> Result.defaultWith (fun errors -> failtest $"%A{errors}")
         |> fun events -> page 0 events "The tide hisses over cold sand below the cliffs.")

/// The same scene, told again: every page but the first repeats most of its phrases.
let private loop = "Grey fog clings to the wet stones and the sea mutters beyond the dunes."

/// Fresh prose: no phrase shared with any other page here.
let private fresh =
    [ "A gull wheels over the wreck, crying at nothing."
      "Bram counts coins by lantern light while Mira sharpens her knife."
      "Thunder rolls far inland; the horses stamp in their lines."
      "A child's song drifts from a cottage window up the lane."
      "Old rope creaks on the jetty as the boats knock together." ]

let private metricsOf (turns: (Event list * string) list) =
    let pages =
        opening.Value
        :: (turns |> List.mapi (fun index (events, narration) -> page (index + 1) events narration))

    Metrics.ofStory pages 0 0

let private quietLoop count = List.replicate count ([], loop)

let private time = TimeAdvanced 10

[<Tests>]
let tests =
    testList
        "stalls"
        [ test "three quiet pages in one place with the same prose are one stall" {
              // Page 1 is the first telling (nothing earlier to repeat); pages 2 to 4 repeat it.
              let stalls = (metricsOf (quietLoop 4)).Stalls
              Expect.equal stalls.SamePlacePages 4 "never moved"
              Expect.equal stalls.NoNewsPages 4 "nothing happened"
              Expect.equal stalls.RepeatedPages 3 "pages 2 to 4 repeat page 1"
              Expect.equal stalls.StuckPages 3 "stuck"
              Expect.equal stalls.Runs [ 3 ] "one stall of three"
              Expect.equal stalls.LongestRun 3 "longest"
          }

          test "stuck pages count on every turn page; outside safe places, safe pages neither add to a run nor break it" {
              let opened = Evolve.ofPages [ opening.Value ]
              let safe = [ PlaceJudged(opened.PartyLocation, true) ], loop
              let unsafe = [ PlaceJudged(opened.PartyLocation, false) ], loop
              // Page 1 tells it first; 2 is stuck outside; 3 and 4 stuck in safety; 5 and 6 stuck outside again.
              let stalls = (metricsOf [ [], loop; [], loop; safe; [], loop; unsafe; [], loop ]).Stalls
              // #235: the same pages for a run whose places are judged and one whose are not.
              Expect.equal stalls.StuckPages 5 "pages 2 to 6, wherever they ended"
              Expect.equal stalls.Runs [ 5 ] "one stall of five"
              Expect.equal stalls.SafeStuckPages 2 "pages 3 and 4"
              Expect.equal stalls.SafePages 2 "pages 3 and 4 ended in a safe place"
              Expect.equal stalls.RunsOutsideSafe [ 3 ] "#211 §7: one stall across the safe pages"
              Expect.equal stalls.LongestRunOutsideSafe 3 "pages 2, 5 and 6"
          }

          test "two stuck pages are not a stall" {
              let stalls = (metricsOf (quietLoop 3)).Stalls
              Expect.equal stalls.StuckPages 2 "stuck"
              Expect.isEmpty stalls.Runs "below stallLength"
              Expect.equal stalls.LongestRun 2 "longest still reported"
          }

          test "bookkeeping is not news; a new character is" {
              let withTime = metricsOf (List.replicate 4 ([ time ], loop))
              Expect.equal withTime.Stalls.Runs [ 3 ] "time passing does not move a scene on"

              let stranger =
                  opening.Value.Events
                  |> List.pick (function
                      | CharacterCreated character -> Some character
                      | _ -> None)
                  |> fun character ->
                      CharacterCreated
                          { character with
                              Id = CharacterId "stranger"
                              Name = "Stranger"
                              Kind = NonPlayer }

              Expect.isTrue (PlotMetrics.substantive stranger) "a new character is substantive"
              Expect.isFalse (PlotMetrics.substantive time) "time is bookkeeping"
              let broken = metricsOf ([ ([], loop); ([], loop); ([ stranger ], loop); ([], loop); ([], loop) ])
              Expect.equal broken.Stalls.NoNewsPages 4 "one page had news"
              Expect.isEmpty broken.Stalls.Runs "the newcomer splits the run into 1 and 2"
              Expect.equal broken.Stalls.LongestRun 2 "pages 4 and 5"
          }

          test "fresh prose is not stuck, even in one place with nothing new" {
              let stalls = (metricsOf (fresh |> List.map (fun narration -> [], narration))).Stalls
              Expect.equal stalls.SamePlacePages 5 "same place"
              Expect.equal stalls.NoNewsPages 5 "no news"
              Expect.equal stalls.RepeatedPages 0 "no repeats"
              Expect.equal stalls.StuckPages 0 "not stuck"
          }

          test "a page where the party goes somewhere is not stuck" {
              let shore =
                  opening.Value.Events
                  |> List.pick (function
                      | LocationCreated location -> Some location
                      | _ -> None)

              let cave =
                  { shore with
                      Id = LocationId "cave"
                      Name = "Cave" }

              let moved =
                  metricsOf
                      [ ([], loop)
                        ([], loop)
                        ([ LocationCreated cave; PartyMoved(cave.Id, []) ], loop)
                        ([], loop)
                        ([], loop) ]

              Expect.equal moved.Stalls.SamePlacePages 4 "page 3 moved"
              Expect.isEmpty moved.Stalls.Runs "the move splits the run"
          }

          test "a round page ends a run and is not scored" {
              let pages =
                  opening.Value
                  :: [ page 1 [] loop
                       page 2 [] loop
                       page 3 [] loop
                       { page 4 [] loop with Round = Some 1 }
                       page 5 [] loop ]

              let stalls = (Metrics.ofStory pages 0 0).Stalls
              Expect.equal stalls.SamePlacePages 4 "four turn pages scored"
              Expect.equal stalls.StuckPages 3 "pages 2, 3 and 5"
              Expect.isEmpty stalls.Runs "2-3 and 5: the round page splits them"
          }

          test "a failed check that changes nothing is counted; one with news, or a pass, is not" {
              let mira = (Evolve.ofPages [ opening.Value ]).Party |> List.head

              let roll success =
                  Checked(
                      mira,
                      SkillCheck Athletics,
                      15,
                      { Faces = [ 7 ]
                        Kept = 7
                        Modifier = 2
                        Total = 9
                        Advantage = Normal },
                      success
                  )

              let pages =
                  opening.Value
                  :: [ { page 1 [] loop with
                           Rolls = [ roll false ] }
                       { page 2 [ FactSet("rope", "frayed") ] loop with
                           Rolls = [ roll false ] }
                       { page 3 [] loop with
                           Rolls = [ roll true ] }
                       page 4 [] loop
                       { page 5 [] loop with
                           Rolls = [ roll false ]
                           Round = Some 1 } ]

              let stalls = (Metrics.ofStory pages 0 0).Stalls
              Expect.equal stalls.FailedPages 2 "pages 1 and 2 (page 5 is a round page)"
              Expect.equal stalls.FailedUnchanged 1 "page 2 set a fact"
          }

          test "a failed check that costs the party is not counted as changing nothing" {
              let party = (Evolve.ofPages [ opening.Value ]).Party
              let mira = party |> List.head
              let stranger = CharacterId "stranger"

              let roll =
                  Checked(
                      mira,
                      SkillCheck Athletics,
                      15,
                      { Faces = [ 7 ]
                        Kept = 7
                        Modifier = 2
                        Total = 9
                        Advantage = Normal },
                      false
                  )

              let failedWith number events =
                  { page number events loop with
                      Rolls = [ roll ] }

              let pages =
                  opening.Value
                  :: [ failedWith 1 [ ConditionAdded(mira, Prone, None) ]
                       failedWith 2 [ GoldChanged(mira, -50) ]
                       failedWith 3 [ TagSet(Item(ItemId "rope"), "frayed") ]
                       failedWith 4 [ ExhaustionSet(mira, 1) ]
                       // Not costs: someone else's condition, coins gained, a tag on the place, the clock.
                       failedWith 5 [ ConditionAdded(stranger, Prone, None) ]
                       failedWith 6 [ GoldChanged(mira, 50) ]
                       failedWith 7 [ TagSet(Location(LocationId "cliff-foot"), "misty") ]
                       failedWith 8 [ time ] ]

              let stalls = (Metrics.ofStory pages 0 0).Stalls
              Expect.equal stalls.FailedPages 8 "every page has a failed check"
              Expect.equal stalls.FailedUnchanged 4 "pages 5 to 8"
              Expect.equal stalls.NoNewsPages 8 "a cost is not news: the stuck test is as before"
          }

          test "runs are split by any page that is not stuck" {
              Expect.equal
                  (PlotMetrics.stuckRuns
                      [ Some true; Some true; Some false; Some true; None; Some true; Some true; Some true ])
                  [ 2; 1; 3 ]
                  "runs"

              Expect.equal (PlotMetrics.stuckRuns []) [] "none"
          } ]
