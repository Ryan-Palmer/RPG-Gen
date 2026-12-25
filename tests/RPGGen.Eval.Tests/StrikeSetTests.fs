/// The strike sets and their score (#317, StrikeSet), without a model.
module RPGGen.Eval.Tests.StrikeSetTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private load name = StrikeSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json"))

let private outcome id kind repeat made : StrikeSet.Outcome =
    { Id = id
      Kind = kind
      Shape = "plain"
      Repeat = repeat
      Outcome = made
      Asked = true
      Failed = false
      Seconds = 0.1 }

[<Tests>]
let tests =
    testList
        "strike sets (#317)"
        [ test "the sets load, and every line's hero and target are in its scene" {
              for name, sizes in
                  [ "strikes", [ "attack", 36; "deed", 50; "prepares", 12; "ready", 42 ]
                    "strikes-blind", [ "absent", 4; "attack", 28; "deed", 14; "prepares", 10; "ready", 16 ]
                    "strikes-509", [ "attack", 129; "deed", 23; "draws", 13; "prepares", 40; "ready", 95 ]
                    "strikes-509-gate", [ "attack", 20; "deed", 4; "draws", 1; "prepares", 12; "ready", 15 ]
                    "strikes-509-new", [ "attack", 44 ] ] do
                  let items = load name
                  Expect.equal (items |> List.countBy _.Kind |> List.sort) sizes $"{name}: kinds"
                  Expect.equal (items |> List.distinctBy _.Id |> List.length) items.Length $"{name}: ids"

                  for item in items do
                      let world =
                          (Interpret.view (Fixtures.world item.Fixture) (Fixtures.pages item.Fixture)).Seen.World

                      let actor = CharacterId item.Actor
                      Expect.contains world.Party actor $"{name} {item.Id}: hero"

                      Expect.isTrue (AttackChoice.asks world (StrikeSet.attack item)) $"{name} {item.Id}: asked"

                      let struck =
                          AttackChoice.offeredTargets world world.Characters[actor]
                          |> List.filter (fun other -> not (List.contains other.Id world.Party))
                          |> List.map (fun other -> $"attack:{Id.character other.Id}")

                      let labels =
                          match item.Kind with
                          | "attack" -> "blow" :: struck
                          | "absent" -> [ "refuse" ]
                          | _ -> [ $"no-blow:{item.Actor}" ]

                      Expect.contains labels item.Label $"{name} {item.Id}: label"
          }

          test "a blow lost once is named; a line with no blow needs most of its repeats" {
              let summary =
                  StrikeSet.summarise
                      [ outcome "a" "attack" 1 "attack"
                        outcome "a" "attack" 2 "no-blow"
                        outcome "a" "attack" 3 "attack"
                        outcome "b" "absent" 1 "attack"
                        outcome "c" "ready" 1 "no-blow"
                        outcome "c" "ready" 2 "no-blow"
                        outcome "c" "ready" 3 "attack"
                        outcome "d" "deed" 1 "attack"
                        outcome "e" "prepares" 1 "no-blow"
                        { outcome "f" "prepares" 1 "attack" with
                            Asked = false } ]

              let hits = summary.Right |> List.map (fun (kind, ratio) -> kind, ratio.Hits, ratio.Of)

              Expect.equal
                  hits
                  [ "attack", 1, 1; "absent", 1, 1; "ready", 1, 1; "deed", 0, 1; "prepares", 1, 2 ]
                  "right"

              Expect.equal summary.BlowsLost [ "a" ] "lost in one repeat"
              Expect.equal summary.StillAttacks [ "d"; "f" ] "still an attack"
              Expect.equal summary.NotAsked 1 "not asked"
          }

          test "the no-blow label looks at its own hero only" {
              let act actor kind : PlannedAction =
                  { Actor = CharacterId actor
                    Intent = "x"
                    Kind = kind }

              let wolf = CharacterId "wolf"
              let score = Labelled.score "no-blow:mira"
              Expect.isTrue (score [ act "bram" (Attack(wolf, None)); act "mira" (NoRoll "x") ] []) "the other strikes"

              Expect.isTrue
                  (score [ act "mira" (NoRoll "x") ] [ Refused(CharacterId "bram", "x") ])
                  "the other is refused"

              Expect.isFalse
                  (score [ act "bram" (Attack(wolf, None)); act "mira" (Attack(wolf, None)) ] [])
                  "both strike"

              Expect.isFalse (score [ act "mira" (Impossible "x") ] []) "refused by the Interpreter"

              Expect.isFalse
                  (score [ act "mira" (NoRoll "x") ] [ Refused(CharacterId "mira", "x") ])
                  "refused by the rules"
          } ]
