/// The missed-cast sets and their score (#333, CastSet), without a model.
module RPGGen.Eval.Tests.CastSetTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private load name = CastSet.load (Path.Combine(Context.repoRoot, "evals", "casts", name + ".json"))

[<Tests>]
let tests =
    testList
        "missed-cast sets (#333)"
        [ test "the sets load, and code asks about every line but these" {
              // The first blind set's four are quotes; the second's one is a cast code misses, and counts as missed.
              for name, casts, others, unasked in
                  [ "seen", 15, 17, []; "blind", 30, 30, [ "o08"; "o12"; "o14"; "o24" ]; "blind2", 30, 30, [ "c21" ] ] do
                  let items = load name
                  let world (item: CastSet.Item) = ExploitFixtures.world item.Fixture

                  let isAsked (item: CastSet.Item) =
                      Spellcasting.missedCasts (world item) item.Input Set.empty (CastSet.action item)
                      |> List.exists (fun spell -> spell.Key = item.Spell)

                  Expect.equal
                      (items |> List.countBy _.Kind |> List.sort)
                      [ "cast", casts; "other", others ]
                      $"{name}: kinds"

                  Expect.equal (items |> List.distinctBy _.Id |> List.length) items.Length $"{name}: ids"
                  Expect.equal (items |> List.filter (isAsked >> not) |> List.map _.Id) unasked $"{name}: not asked"

                  for item in items do
                      for target in item.Targets do
                          Expect.isTrue
                              ((world item).Characters.ContainsKey(CharacterId target))
                              $"{name} {item.Id}: {target}"
          }

          test "scored: a cast line on its spell, another line on none; targets apart" {
              let items = load "seen"
              let cast = items |> List.find (fun item -> item.Kind = "cast" && item.Targets = [ "pip" ])
              let other = items |> List.find (fun item -> item.Kind = "other")
              let kind targets = Cast(SpellId cast.Spell, targets)

              let score item kind =
                  CastSet.outcome
                      item
                      1
                      1.0
                      { CastSet.action item with Kind = kind }
                      (if item.Kind = "cast" then [ Shared.marker "spellasked"; Shared.marker "caster" ] else [])

              let outcomes =
                  [ score cast (kind [ CharacterId "pip" ])
                    score cast (kind [])
                    score cast (NoRoll "easy")
                    score other (NoRoll "easy")
                    score other (kind []) ]

              Expect.equal (outcomes |> List.map _.Right) [ true; true; false; true; false ] "right"

              let summary = CastSet.summarise outcomes
              Expect.equal (summary.CastsRead.Hits, summary.CastsRead.Of) (1, 1) "2 of 3 repeats"
              Expect.equal (summary.NotAsked, summary.FailedCalls) ([ other.Id ], 3) "never asked, and failed calls"
              Expect.equal summary.OthersCast [ other.Id ] "in any repeat"
              Expect.equal (summary.TargetsRight.Hits, summary.TargetsRight.Of) (1, 2) "of the casts read"
          } ]
