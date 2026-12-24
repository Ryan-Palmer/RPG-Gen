/// The journey pages' set (#348): it holds what the marks count, and no row of the road table twice.
module RPGGen.Eval.Tests.JourneySetTests

open Expecto
open RPGGen.Eval

[<Tests>]
let tests =
    testList
        "journey pages' set (#348)"
        [ test "48 pages: 20 stops, 8 threats, 16 quiet ones (4 with nights) and 4 of news about a place" {
              let items = JourneySet.items "pages"
              let count wants = items |> List.filter (fun item -> List.contains item.Want wants) |> List.length
              Expect.equal items.Length 48 "all"
              Expect.equal (count [ "traveller"; "need"; "sight"; "find"; "weather" ]) 20 "stops"
              Expect.equal (count [ "threat" ], count [ "quiet"; "night" ], count [ "night" ]) (8, 16, 4) "the rest"
              Expect.equal (count [ "news" ]) 4 "news"
              Expect.equal (items |> List.distinctBy _.Id |> List.length) 48 "each its own"
          }

          test "the third set: as many stops, threats and news, and 8 of its 16 quiet journeys have a night" {
              let count wants =
                  JourneySet.items "pages-3" |> List.filter (fun item -> List.contains item.Want wants) |> List.length

              Expect.equal (count [ "traveller"; "need"; "sight"; "find"; "news" ]) 22 "told from the road table"
              Expect.equal (count [ "threat" ], count [ "weather" ], count [ "news" ]) (8, 2, 4) "code's own, and news"
              Expect.equal (count [ "quiet" ], count [ "night" ]) (8, 8) "quiet"
              Expect.equal (JourneySet.byCode "pages-3").Length 38 "told by code"
              Expect.equal (JourneySet.byNarrator "pages-3").Length 10 "told by the Narrator"
              Expect.isEmpty (JourneySet.byCode "pages-3" |> List.collect _.Named) "no name that is not to be told"
          }

          test "the fourth set: ten quiet walks of one day and six changes of weather, all the Narrator's" {
              let items = JourneySet.items "pages-4"
              Expect.equal (items |> List.countBy _.Want |> List.sort) [ "quiet", 10; "weather", 6 ] "what they meet"
              Expect.equal (JourneySet.byNarrator "pages-4").Length 16 "none by code"
              Expect.equal (items |> List.distinctBy _.Id |> List.length) 16 "each its own"
          }

          test "how alike the pages begin: the share of pages for each word of their first two sentences" {
              let alike, common =
                  RoadsCommand.openings [ "Mud. Boots in mud. Rain."; "Boots again. Then the ford. Mud." ]

              Expect.equal (Map.ofList common) (Map [ "boot", 1.0; "mud", 0.5; "ford", 0.5 ]) "the rain is third"
              Expect.floatClose Accuracy.high alike (2.0 / 3.0) "their mean"
              Expect.equal (RoadsCommand.openings []) (0.0, []) "no pages"
          }

          test "the tuning pages tell none of the same things" {
              let told set = JourneySet.items set |> List.collect (_.Told >> Option.toList) |> Set.ofList
              Expect.isEmpty (Set.intersect (told "pages") (told "pages-tune")) "no row in both"
              let known = told "pages-tune" + told "pages-tune-3"
              Expect.isEmpty (Set.intersect (told "pages-3") known) "nor what a tuning page tells"
          }

          test "no beat gives away a hidden place or the roadside's name" {
              for item in List.collect JourneySet.items [ "pages"; "pages-tune"; "pages-3"; "pages-4" ] do
                  for name in item.Never do
                      Expect.isFalse (item.Beat.Contains name) $"{item.Id}: {name}"
          } ]
