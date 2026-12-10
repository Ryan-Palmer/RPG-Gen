module RPGGen.Eval.Tests.RecreationTests

open Expecto
open RPGGen.Eval

[<Tests>]
let tests =
    testList
        "recreations (#55, #58)"
        [ test "only named people count: kinds, roles and epithets do not" {
              for name in
                  [ "Goblin"
                    "Goblin 2"
                    "Grey Wolf"
                    "Cave Dweller"
                    "Hooded Figure"
                    "The Watcher"
                    "Gondolier"
                    "Dwarf Skeleton"
                    "Customs Guard" ] do
                  Expect.isFalse (Metrics.isNamedPerson name) name

              for name in [ "Barnaby"; "Pip"; "Old Man Kaelen" ] do
                  Expect.isTrue (Metrics.isNamedPerson name) name
          } ]
