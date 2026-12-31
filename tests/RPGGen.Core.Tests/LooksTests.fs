/// Whose look the storyteller's answer may not rewrite (docs/design/looks-and-roads.md).
module RPGGen.Core.Tests.LooksTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private tam = CharacterId "old-tam"
let private look who text = UpdateDescription(EntityRef.Character who, text)

[<Tests>]
let tests =
    testList
        "Looks"
        [ test "a passing state is no look for a hero; the other ops stand" {
              let fact = SetFact("fog", "unnatural")
              let state = look (List.head world.Party) "is no longer unconscious"
              let kept, dropped = Looks.dropRewritten world [] [ state; fact ]
              Expect.equal kept [ fact ] "the rest"
              Expect.equal (dropped |> List.map _.Op) [ state ] "her look stays"

              Expect.stringContains
                  dropped.Head.Errors.Head
                  world.Characters[List.head world.Party].Name
                  "the reason names her"
          }

          test "a companion's look and a stranger's may change" {
              let joined =
                  { world with
                      Party = world.Party @ [ tam ] }

              let change = [ look tam "calm now, his net mended" ]
              Expect.equal (Looks.dropRewritten world [] change) (change, []) "a stranger"
              Expect.equal (Looks.dropRewritten joined [] change) (change, []) "a companion"
          }

          test "the dead keep their look; one who died on this page may get that of a body" {
              let death = LifeChanged(tam, Dead)
              let after = Evolve.fold world [ death ]
              let change = [ look tam "The creature is heavily wounded and enraged." ]
              Expect.equal (Looks.dropRewritten after [ death ] change) (change, []) "died on this page"
              let kept, dropped = Looks.dropRewritten after [] change
              Expect.isEmpty kept "dead before it"
              Expect.equal (dropped |> List.map _.Op) change "dropped"
          } ]
