/// The soak marks (#32; docs/evals.md "Soak"), on a hand-built 25-page story after the compass opening.
module RPGGen.Eval.Tests.SoakTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private page number events narration : Page =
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

/// Prose no other page shares: words spelled from the page number (letters only, as the phrase code reads them).
let private fresh (number: int) =
    let tag = string number |> String.map (fun digit -> char (int 'a' + int digit - int '0'))

    [ for word in [ "wolk"; "brin"; "carth"; "dulm"; "esk"; "farn"; "gorl"; "hask"; "ivel"; "jorn"; "kesh"; "lorm" ] ->
          word + tag ]
    |> String.concat " "

/// The same prose every time: pages 11 to 20 tell it again and again.
let private loop =
    "grey fog clings to the wet stones and the sea mutters beyond the dunes all night long"

let private story =
    lazy
        (let opening =
            Setup.opening Samples.compass
            |> Result.defaultWith (fun errors -> failtest $"%A{errors}")
            |> fun events -> page 0 events "the tide hisses over cold sand below the cliffs"

         let world = Evolve.fold Evolve.empty opening.Events

         let someone =
             opening.Events
             |> List.pick (function
                 | CharacterCreated character -> Some character
                 | _ -> None)

         let tamsin id =
             { someone with
                 Id = CharacterId id
                 Name = "Tamsin"
                 Kind = NonPlayer
                 Location = world.PartyLocation }

         let events number =
             match number with
             | 1 -> [ CharacterCreated(tamsin "tamsin") ] // new: not a re-creation
             | 3 -> [ GoldChanged(world.Party.Head, -1_000_000) ] // a lasting break: counts once, here
             | 15 -> [ CharacterCreated(tamsin "tamsin-2") ] // Tamsin is still here: a re-creation
             | _ -> []

         opening
         :: [ for number in 1..25 ->
                  page number (events number) (if number > 10 && number <= 20 then loop else fresh number) ])

[<Tests>]
let tests =
    testList
        "soak (#32)"
        [ test "a story is cut into windows of 10 turn pages, the last one short" {
              let windows = (Metrics.ofStory story.Value 0 0).Soak
              Expect.equal (windows |> List.map _.Pages) [ 10; 10; 5 ] "pages per window"
              Expect.equal (windows |> List.map _.Violations) [ 1; 0; 0 ] "a lasting break counts once, where it began"
              Expect.equal (windows |> List.map _.RecreationPages) [ 0; 1; 0 ] "the second Tamsin"
              Expect.equal (windows |> List.map _.FirstOpsRequested) [ 0; 0; 0 ] "no ops requested"

              Expect.isTrue
                  (windows[1].EchoSum > 5.0 && windows[0].EchoSum < 0.5)
                  "the loop echoes, fresh prose does not"
          }

          test "the scorecard pools full windows by position; drift is the last minus the first" {
              let metrics = Metrics.ofStory story.Value 2 0

              let soak =
                  (Scorecard.overall
                      [ { Scenario = "compass-cooperative"
                          Seed = 1
                          Metrics = metrics } ])
                      .Soak

              Expect.equal (soak.Windows |> List.map _.Window) [ 1; 2 ] "the short third window is left out"
              Expect.equal (soak.Windows |> List.map _.FirstPage) [ 1; 11 ] "first pages"
              Expect.equal soak.ShortStories 1 "25 pages is under 50"

              let drift = soak.Drift |> Option.defaultWith (fun () -> failtest "two windows give a drift")
              Expect.equal (drift.From, drift.To) (1, 2) "windows"
              Expect.floatClose Accuracy.high drift.ViolationsPerPage -0.1 "one break in window 1, none in 2"
              Expect.floatClose Accuracy.high drift.Recreations 0.1 "one re-creation in window 2"
              Expect.isGreaterThan drift.EchoMean 0.5 "the loop"
          }

          test "a story ends on the page where the last hero dies, and is then not a short one (#279)" {
              let world = Evolve.fold Evolve.empty story.Value.Head.Events
              let first, others = world.Party.Head, world.Party.Tail
              Expect.isNonEmpty others "a party of two or more"

              let dying number ids (page: Page) =
                  if page.Number = number then
                      { page with
                          Events = page.Events @ (ids |> List.map (fun id -> LifeChanged(id, Dead))) }
                  else
                      page

              let run (pages: Page list) : Scorecard.StoryRun =
                  { Scenario = "compass-adversarial"
                    Seed = 2
                    Metrics = Metrics.ofStory pages 0 0 }

              let oneDead = story.Value |> List.map (dying 4 [ first ])
              let allDead = oneDead |> List.map (dying 7 others)
              Expect.isNone (Metrics.endOf story.Value) "a living party plays on"
              Expect.isNone (Metrics.endOf oneDead) "one hero is left"

              Expect.equal
                  (Metrics.endOf allDead)
                  (Some { Cause = Metrics.PartyDead; Page = 7 })
                  "the page of the last death, not of the first, nor the last page played"

              let overall = Scorecard.overall [ run oneDead; run allDead ]
              Expect.equal overall.Soak.ShortStories 1 "only the story that did not end is short"

              Expect.equal
                  (overall.Ended |> List.map (fun ending -> ending.Scenario, ending.Seed, ending.Cause, ending.Page))
                  [ "compass-adversarial", 2, Metrics.PartyDead, 7 ]
                  "the scorecard says which story ended, how and where"
          }

          test "a story under two full windows has no drift" {
              let metrics = Metrics.ofStory (story.Value |> List.take 15) 0 0

              let soak =
                  (Scorecard.overall
                      [ { Scenario = "short"
                          Seed = 1
                          Metrics = metrics } ])
                      .Soak

              Expect.equal soak.Windows.Length 1 "one full window"
              Expect.isNone soak.Drift "no drift"
          } ]
