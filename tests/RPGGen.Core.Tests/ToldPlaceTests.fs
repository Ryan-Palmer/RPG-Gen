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

/// The answers in both orders, with "here" at these shares.
let private answers straight turned =
    [ ToldPlace.orders[0], Some(Map [ "A", straight; "B", 0.0; "C", 1.0 - straight ])
      ToldPlace.orders[1], Some(Map [ "A", 1.0 - turned; "B", 0.0; "C", turned ]) ]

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

          test "a name is found after a fight's lines, which end without a full stop" {
              let pages =
                  [ opening; page 1 $"The wolf attacks {hero}: miss {hero} says: “We will go to the mill.”" [] ]

              Expect.isEmpty (told pages) "a hero's own words are not told to them"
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

          test "a telling is chosen only when it is sure in both orders, the surest of them" {
              let telling says : ToldPlace.Telling = { By = None; Says = says }
              let one, two = telling "one one", telling "two two"
              Expect.equal (ToldPlace.chosen [ one, answers 0.9 0.85; two, answers 0.95 0.9 ]) (Some two) "the surest"
              Expect.equal (ToldPlace.chosen [ one, answers 0.9 0.85; two, answers 0.99 0.5 ]) (Some one) "both orders"
              Expect.isNone (ToldPlace.chosen [ one, answers 0.99 0.5 ]) "in doubt in one"
              Expect.isNone (ToldPlace.chosen [ one, List.truncate 1 (answers 0.99 0.99) ]) "one order alone"

              Expect.isNone
                  (ToldPlace.chosen [ one, [ ToldPlace.orders[0], None; ToldPlace.orders[1], None ] ])
                  "no answer"

              Expect.isNone (ToldPlace.chosen []) "nothing told"
          } ]
