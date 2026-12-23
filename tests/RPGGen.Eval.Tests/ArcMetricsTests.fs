/// The story arc's marks (#211; docs/evals.md "The story arc"), on hand-built pages.
module RPGGen.Eval.Tests.ArcMetricsTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private page number narration (events: Event list) (arced: Event list) : Page =
    { Number = number
      Input = "We look around."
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
      Arced = (if arced.IsEmpty then None else Some arced)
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

let private start = LocationId "quay"

let private place: Location =
    { Id = start
      Name = "The Quay"
      Description = ""
      Visual = ""
      Exits = []
      Tags = Set.empty }

let private entry key name kind bound : CastEntry =
    { Key = CastKey key
      Pronouns = None
      Kind = kind
      Name = name
      Role = $"{name} moves stolen bells for the canal guild"
      Wants = None
      Bound = bound
      Safe = false
      Hub = None }

let private beat key turn what (routes: Route list) : Beat =
    { Key = BeatKey key
      Act = 1
      What = what
      Lead = $"the lead to {key} lies under the old quay"
      Turn = turn
      Needs = [ CastKey "k2" ]
      Routes = routes
      Opened = None
      Pushed = None
      Reached = None
      Lost = None }

let private arc: Arc =
    let route: Route =
        { Text = "a rumour"
          Via = Some(CastKey "k2") }

    { Throughline = "t"
      Ending = "e"
      Opening =
        { Place = CastKey "k1"
          Situation = "s"
          Present = [] }
      Acts =
        [ { Number = 1
            Question = "q"
            Front =
              { Name = "f"
                Owner = None
                Wants = "w"
                Steps = [ "a"; "b"; "c" ]
                Pace = ClockPace.Steady
                TimeBound = false }
            Began = Some 0
            Ended = None
            Detailed = true } ]
      Beats =
        [ beat "a1" true "the bell lies broken up in the guild foundry" [ route; route; route ]
          beat "a2" false "the keeper admits he sold the key" [ route; route; route ] ]
      Cast = [ entry "k1" "The Quay" CastPlace (Some(Location start, 0)); entry "k2" "Oriel" CastPerson None ]
      Closed = None }

/// A non-player made as a page makes one.
let private person (name: string) : Character =
    let world = Evolve.fold Evolve.empty [ StoryBegan(Evolve.emptyBible, start); LocationCreated place ]

    let ctx: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let made: NewCharacter =
        { Name = name
          Pronouns = None
          Concept = name
          Visual = name
          Description = name
          StatBlock = None
          Attitude = Indifferent
          Place = Place "here"
          Carrying = [] }

    let _, events, _ = Decide.applyOps ctx world [ CreateCharacter made ]

    events
    |> List.pick (fun event ->
        match event with
        | CharacterCreated character -> Some character
        | _ -> None)

[<Tests>]
let tests =
    testList
        "arc marks"
        [ test "acts, binds, near misses, leaks and judged places are counted from the arc events" {
              let pages =
                  [ page 0 "" [ StoryBegan(Evolve.emptyBible, start); LocationCreated place; ArcDrafted arc ] []
                    page 1 "Somewhere the bell lies broken up in the guild foundry, they say." [] []
                    page 2 "A woman steps out." [ CharacterCreated(person "Oriel the Fence") ] []
                    page
                        3
                        "Oriel nods."
                        [ CharacterCreated(person "Oriel") ]
                        [ CastBound(CastKey "k2", Character(CharacterId "oriel"), 3); PlaceJudged(start, true) ]
                    page 4 "It is done." [] [ BeatReached(BeatKey "a1", 4); ActEnded(1, 4) ] ]

              // Worlds of the pages' own events only, as Metrics.ofStory passes: the marks must read the plot step's events.
              let worlds =
                  pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

              let marks = PlotMetrics.arcMarks pages worlds
              Expect.equal marks.Arcs 1 "an arc"
              Expect.equal marks.ActsEnded 1 "one act"
              Expect.equal marks.ActEnds [ 4 ] "after four turn pages"
              Expect.equal marks.BeatsReached 1 "one beat"
              Expect.equal marks.CastDue 1 "Oriel was due"
              Expect.equal marks.CastBound 1 "and bound"
              Expect.equal marks.NearMisses [] "Oriel the Fence missed Oriel, but Oriel was bound on page 3 (#234)"
              Expect.equal marks.ArcLeaks [ 1 ] "the beat read out before it happened"
              Expect.equal (marks.PlacesJudged, marks.PlacesSafe) (1, 1) "judged"
              Expect.equal marks.SafePages 2 "pages 3 and 4"
          }

          test
              "a story whose plot step made someone (a sited clue) scores: later pages may refer to them (smoke run 5 crash)" {
              let oriel = person "Oriel"

              let sited =
                  { place with
                      Id = LocationId "the-foundry"
                      Name = "The Foundry" }

              let pages =
                  [ page 0 "" [ StoryBegan(Evolve.emptyBible, start); LocationCreated place; ArcDrafted arc ] []
                    page
                        1
                        "A woman waits."
                        []
                        [ CharacterCreated oriel
                          CastBound(CastKey "k2", Character oriel.Id, 1)
                          LocationCreated sited ]
                    page
                        2
                        "Oriel bristles."
                        [ AttitudeChanged(oriel.Id, Hostile)
                          Damaged(
                              oriel.Id,
                              2,
                              Slashing,
                              "a cut",
                              { oriel.Hp with
                                  Current = oriel.Hp.Current - 2 }
                          ) ]
                        []
                    page 3 "They go in." [ PartyMoved(sited.Id, []) ] [] ]

              let metrics = Metrics.ofStory pages 0 0
              Expect.equal metrics.InvariantViolations [] "no violation"
              Expect.equal metrics.Arc.CastBound 1 "bound"

              // The plot step closes the book after page 3 (#279): its event is on the page's Arced, not in Events.
              let closed =
                  pages
                  |> List.map (fun page ->
                      if page.Number = 3 then
                          { page with
                              Arced = Some(Option.defaultValue [] page.Arced @ [ BookClosed 3 ]) }
                      else
                          page)

              Expect.isNone metrics.Ended "the book is open"

              Expect.equal
                  (Metrics.ofStory closed 0 0).Ended
                  (Some { Cause = Metrics.BookClosed; Page = 3 })
                  "a closed book ends the story"
          }

          test "an unreached beat's lead read out is no leak: leads are meant to be shown (#233)" {
              let pages =
                  [ page 0 "" [ StoryBegan(Evolve.emptyBible, start); LocationCreated place; ArcDrafted arc ] []
                    page 1 "Pip learns the lead to a2 lies under the old quay." [] [] ]

              let marks = PlotMetrics.arcMarks pages (Pacing.worldsOf pages)
              Expect.equal marks.ArcLeaks [] "a lead is not hidden"
          }

          test "looks written and refused are counted from the pages' arc events (#243)" {
              let target = EntityRef.Location place.Id

              let pages =
                  [ page 0 "" [ StoryBegan(Evolve.emptyBible, start); LocationCreated place; ArcDrafted arc ] []
                    page 1 "a" [] [ LookRefused(target, "away") ]
                    page 2 "b" [] [ LookWritten(target, "a squat stone hut", "a squat stone hut") ] ]

              let marks = PlotMetrics.arcMarks pages (Pacing.worldsOf pages)
              Expect.equal (marks.LooksWritten, marks.LooksRefused) (1, 1) "one each"
          }

          test "revisions are the ArcRevised events, with no kept edit too; old runs' edits make inferred ones (#234)" {
              let reword = ArcEdited(RewordBeat(BeatKey "a2", "the keeper sold the key twice"), FrontFilled 1)

              let pages =
                  [ page 0 "" [ StoryBegan(Evolve.emptyBible, start); LocationCreated place; ArcDrafted arc ] []
                    page 1 "a" [] [ ArcRevised(Drift 8, 1) ]
                    page 2 "b" [] [ ArcRevised(FrontFilled 1, 2); reword; reword ]
                    // As recorded before 68ed77d: edits with no ArcRevised.
                    page 3 "c" [] [ reword ] ]

              let marks = PlotMetrics.arcMarks pages (Pacing.worldsOf pages)

              Expect.equal
                  marks.Revisions
                  [ "drift", 0; "front filled", 2; "front filled", 1 ]
                  "a revision with no kept edit counts, with 0 edits"

              Expect.equal marks.RevisionsInferred 1 "page 3's revision is inferred"
          }

          test "a push with the drift complication is a drift push; one without waited for its cast (#234)" {
              let drifted =
                  { DmNotebook.Empty with
                      Pending = [ Complication(Some "the bell lies broken up in the guild foundry") ] }

              let nudged =
                  { DmNotebook.Empty with
                      Pending = [ Complication(Some "the tide turns") ] }

              let pages =
                  [ page 0 "" [ StoryBegan(Evolve.emptyBible, start); LocationCreated place; ArcDrafted arc ] []
                    page 1 "a" [] [ BeatPushed(BeatKey "a2", 1) ]
                    { page 2 "b" [] [ BeatPushed(BeatKey "a2", 2) ] with
                        Plotted = Some nudged }
                    { page 3 "c" [] [ BeatPushed(BeatKey "a1", 3) ] with
                        Plotted = Some drifted } ]

              let marks = PlotMetrics.arcMarks pages (Pacing.worldsOf pages)
              Expect.equal marks.Pushes 1 "page 3: the drift push names its beat"
              Expect.equal marks.WaitPushes 2 "pages 1 and 2: a stall nudge's complication is not the push's"
          }

          test "near misses are cast entries never bound, each once, shown by the first miss (#234)" {
              let pages =
                  [ page 0 "" [ StoryBegan(Evolve.emptyBible, start); LocationCreated place; ArcDrafted arc ] []
                    page 1 "A woman steps out." [ CharacterCreated(person "Oriel the Fence") ] []
                    page 2 "Another." [ CharacterCreated(person "Oriel Vane") ] []
                    page 3 "And another." [ CharacterCreated(person "Oriel the Fence") ] [] ]

              let marks = PlotMetrics.arcMarks pages (Pacing.worldsOf pages)
              Expect.equal marks.NearMisses [ "p1: Oriel the Fence for Oriel" ] "one entry, one miss"
              Expect.equal (marks.CastDue, marks.CastBound) (1, 0) "due, never bound"
          }

          test
              "a cast entry a revision replaced keeps its key: its earlier near miss counts unless the key is bound (#234 review)" {
              let replace = ArcEdited(ReplaceCast(CastKey "k2", "Vane", "Vane moves stolen bells", None), Drift 8)

              let pages bound =
                  [ page 0 "" [ StoryBegan(Evolve.emptyBible, start); LocationCreated place; ArcDrafted arc ] []
                    page 1 "A woman steps out." [ CharacterCreated(person "Oriel the Fence") ] []
                    page 2 "Time passes." [] [ ArcRevised(Drift 8, 2); replace ]
                    page 3 "Vane nods." [ CharacterCreated(person "Vane") ] bound ]

              let marks events = PlotMetrics.arcMarks (pages events) (Pacing.worldsOf (pages events))

              Expect.equal
                  (marks []).NearMisses
                  [ "p1: Oriel the Fence for Oriel" ]
                  "replaced and never bound: the miss on its old name stands"

              Expect.equal
                  (marks [ CastBound(CastKey "k2", Character(CharacterId "vane"), 3) ]).NearMisses
                  []
                  "bound under its new name: no miss"
          }

          test "a story with no arc counts nothing" {
              let pages =
                  [ page 0 "" [ StoryBegan(Evolve.emptyBible, start); LocationCreated place ] []; page 1 "x" [] [] ]

              let marks = PlotMetrics.arcMarks pages (Pacing.worldsOf pages)
              Expect.equal (marks.Arcs, marks.ActsEnded, marks.ArcLeakPages) (0, 0, 0) "nothing"
          } ]
