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

          test "the tuning pages tell none of the same things" {
              let told set = JourneySet.items set |> List.collect (_.Told >> Option.toList) |> Set.ofList
              Expect.isEmpty (Set.intersect (told "pages") (told "pages-tune")) "no row in both"
          }

          test "no beat gives away a hidden place or the roadside's name" {
              for item in JourneySet.items "pages" @ JourneySet.items "pages-tune" do
                  for name in item.Never do
                      Expect.isFalse (item.Beat.Contains name) $"{item.Id}: {name}"
          } ]
