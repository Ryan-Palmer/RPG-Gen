/// What the party was told of a place it comes to (#498, docs/design/told-places.md section 6): what counts, since when, and when the answer is sure.
module RPGGen.Core.Tests.ToldPlaceTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mill = LocationId "far-mill"

let private page number beat events : Page =
    { Number = number
      Input = ""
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
      Beat = beat
      Summary = ""
      Narration = beat
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private opening =
    page
        0
        "They stood on the shore."
        (setupEvents
         @ [ LocationCreated
                 { world.Locations[world.PartyLocation] with
                     Id = mill
                     Name = "Far Mill"
                     Exits = [] } ])

let private told pages = ToldPlace.since pages (Evolve.ofPages pages) mill

let private hero = world.Characters[world.Party.Head].Name

let private odds none first = Some(Map [ "A", first; "B", 1.0 - none - first; "C", none ])

[<Tests>]
let tests =
    testList
        "told of a place"
        [ test "what somebody says, lore and facts; not what a hero says" {
              let pages =
                  [ opening
                    page 1 "Old Tam points inland. Old Tam says: “A light burns in the mill.”" []
                    page 2 $"{hero} frowns. {hero} says: “We will go to the mill.”" []
                    page
                        3
                        "They look about."
                        [ LoreAdded "The mill wheel is broken."; FactSet("mill-door", "It is barred.") ] ]

              Expect.equal
                  (told pages)
                  [ { By = Some "Old Tam"
                      Says = "A light burns in the mill." }
                    { By = None
                      Says = "The mill wheel is broken." }
                    { By = None
                      Says = "mill door: It is barred." } ]
                  "in order"
          }

          test "only since the party last stood there" {
              let pages =
                  [ opening
                    page 1 "Old Tam says: “A light burns in the mill.”" [ PartyMoved(mill, world.Party) ]
                    page 2 "Old Tam says: “Somebody hid in the loft.”" [ PartyMoved(world.PartyLocation, world.Party) ] ]

              Expect.equal (told pages |> List.map _.Says) [ "Somebody hid in the loft." ] "the first had its page"
          }

          test "the newest twelve, each once" {
              let pages =
                  opening
                  :: [ for number in 1..14 -> page number "They wait." [ LoreAdded $"Sign number {number}." ] ]

              let says = told pages |> List.map _.Says

              Expect.equal
                  (List.length says, List.head says, List.last says)
                  (12, "Sign number 3.", "Sign number 14.")
                  "the last ones"
          }

          test "a telling is chosen only when none is unlikely in both orders" {
              let tellings: ToldPlace.Telling list =
                  [ { By = None; Says = "one one" }; { By = None; Says = "two two" } ]

              let orders = ToldPlace.orders tellings
              Expect.equal orders [ [ Some 0; Some 1; None ]; [ None; Some 1; Some 0 ] ] "two orders"
              let straight = orders[0], odds 0.001 0.9
              // Turned round, A is "none" and C the first telling.
              let turned none = orders[1], odds (0.99 - none) none
              Expect.equal (ToldPlace.chosen tellings [ straight; turned 0.001 ]) (Some tellings[0]) "sure"
              Expect.isNone (ToldPlace.chosen tellings [ straight; turned 0.3 ]) "in doubt in one"
              Expect.isNone (ToldPlace.chosen tellings [ straight; orders[1], None ]) "no answer"
          } ]
