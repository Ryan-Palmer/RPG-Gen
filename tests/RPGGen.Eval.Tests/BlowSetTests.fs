/// The blow sets and their score (#314, BlowSet), without a model.
module RPGGen.Eval.Tests.BlowSetTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private load name = BlowSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json"))

let private act kind : PlannedAction =
    { Actor = CharacterId "fenn"
      Intent = "x"
      Kind = kind }

let private outcome id kind made label : BlowSet.Outcome =
    { Id = id
      Kind = kind
      Shape = "plain"
      Forced = "Self"
      Repeat = 1
      Outcome = made
      Right = BlowSet.right label made
      Seconds = 1.0 }

[<Tests>]
let tests =
    testList
        "blow sets (#314)"
        [ test "the sets load, and every line's actor and target are in its fixture" {
              for name, sizes in
                  [ "interpreter-blows", [ "absent", 10; "attack", 8; "thing", 16 ]
                    "interpreter-blows-blind", [ "absent", 10; "attack", 10; "thing", 16 ]
                    "interpreter-blows-other", [ "other", 6 ] ] do
                  let items = load name
                  Expect.equal (items |> List.countBy _.Kind |> List.sort) sizes $"{name}: kinds"
                  Expect.equal (items |> List.distinctBy _.Id |> List.length) items.Length $"{name}: ids"

                  for item in items do
                      let world = BlowSet.world item
                      let actor = CharacterId item.Actor
                      Expect.contains world.Party actor $"{name} {item.Id}: actor"

                      let offered =
                          AttackChoice.offeredTargets world world.Characters[actor]
                          |> List.map (fun other -> $"attack:{Id.character other.Id}")

                      let labels =
                          match item.Kind with
                          | "attack" -> offered
                          | "absent" -> [ "refuse" ]
                          | _ -> [ "played" ]

                      Expect.contains labels item.Label $"{name} {item.Id}: label"
          }

          test "a thing line is asked twice when a hostile creature is in sight" {
              let forced id =
                  load "interpreter-blows" |> List.find (fun item -> item.Id = id) |> BlowSet.attacks |> List.map fst

              Expect.equal (forced "t01") [ BlowSet.Self ] "nobody hostile on the steps"
              Expect.equal (forced "t07") [ BlowSet.Self; BlowSet.Foe ] "the wolf on the beach"
              Expect.equal (forced "t20") [ BlowSet.Self ] "an absent target, wolf or not"
          }

          test "a line needs most of its repeats; an attack that stops being one is named" {
              let summary =
                  BlowSet.summarise
                      [ outcome "a" "thing" "played" "played"
                        outcome "b" "thing" "refused" "played"
                        outcome "c" "attack" "played" "attack:wolf"
                        outcome "d" "attack" "attack:bram" "attack:wolf" ]

              let hits = summary.Right |> List.map (fun (group, ratio) -> group, ratio.Hits, ratio.Of)
              Expect.equal hits [ "thing/Self", 1, 2; "attack/Self", 0, 2 ] "right"
              Expect.equal summary.AttacksLost [ "c" ] "the attack on Bram is wrong, not lost"
              Expect.equal summary.Wrong [ "b/Self: refused"; "c/Self: played"; "d/Self: attack:bram" ] "wrong"
          }

          test "the played label: nothing refused and nobody attacked" {
              let check = act (Check("x", AbilityCheck Strength, Easy, Normal, None))
              let fenn = CharacterId "fenn"
              Expect.isTrue (Labelled.score "played" [ check ] []) "a check"
              Expect.isTrue (Labelled.score "played" [ act (NoRoll "x") ] []) "no roll"
              Expect.isFalse (Labelled.score "played" [ act (Impossible "x") ] []) "refused by the Interpreter"
              Expect.isFalse (Labelled.score "played" [ check ] [ Refused(fenn, "x") ]) "refused by the rules"

              let roll =
                  { Faces = [ 10 ]
                    Kept = 10
                    Modifier = 0
                    Total = 10
                    Advantage = Normal }

              let struck = Attacked(fenn, CharacterId "wolf", "Dagger", roll, 10, true, false, 3)
              Expect.isFalse (Labelled.score "played" [ check ] [ struck ]) "somebody was attacked"
          } ]
