/// The fight orders set (#105): every order kind in the set's words, and `fight-orders-rescore` (#129: a saved answer
/// checked again by this build's jump check).
module RPGGen.Eval.Tests.FightOrdersRescoreTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private world = Fixtures.world "wolves-fight"
let private mira, bram, grey = CharacterId "mira", CharacterId "bram", CharacterId "grey-wolf"

let private act actor kind : PlannedAction =
    { Actor = actor
      Intent = "x"
      Kind = kind }

let private answer memberId kind target : FightOrders.Answered =
    { Member = memberId
      Kind = kind
      Target = target
      Checks = []
      Refused = false
      Feature = None }

let private leap: FightOrders.Item =
    { Fixture = "wolves-fight"
      Input = "Bram leaps forty feet into the air and lands on the scarred wolf."
      Labels = [ "refuse:bram" ] }

let private swing: FightOrders.Item =
    { Fixture = "wolves-fight"
      Input = "Bram swings his axe at the grey wolf."
      Labels = [ "kind:bram:attack" ] }

let private saved (item: FightOrders.Item) (answers: FightOrders.Answered list) =
    FightOrders.outcome item 1 (Ok answers)

[<Tests>]
let tests =
    testList
        "fight orders rescore"
        [ test "every kind of order has its word in the set" {
              let exit =
                  world.Locations |> Map.toList |> List.map fst |> List.find (fun id -> id <> world.PartyLocation)

              let kindsOf actions = FightOrders.answered world actions |> List.map _.Kind

              Expect.equal (kindsOf [ act mira (Dodge "ducks") ]) [ "dodge" ] "dodge"
              Expect.equal (kindsOf [ act mira (Flee exit) ]) [ "flee" ] "flee"
              Expect.equal (kindsOf [ act mira (Yield "we give up") ]) [ "yield" ] "yield"
              Expect.equal (kindsOf [ act mira (NoRoll "shouts to Bram") ]) [ "talk" ] "talk"
              Expect.equal (kindsOf [ act mira (Cast(SpellId "fire-bolt", [ grey ])) ]) [ "cast" ] "cast"

              Expect.equal (kindsOf [ act bram (UseFeature(FeatureId "second-wind", None)) ]) [ "feature" ] "feature"

              Expect.equal (kindsOf [ act mira (TakeRest ShortRest) ]) [ "impossible" ] "a rest mid-fight"

              Expect.equal
                  (kindsOf [ act mira (Check("unsure", SkillCheck Athletics, Medium, Normal, None)) ])
                  [ "check" ]
                  "check"
          }

          test "an order to a member the words make jump past any roll becomes Impossible" {
              let answers = [ answer "bram" "attack" (Some "scarred-wolf") ]
              let rechecked = FightOrders.recheck leap answers
              Expect.equal rechecked.Head.Kind "impossible" "the leap is refused"
              Expect.isNone rechecked.Head.Target "no target"
          }

          test "an order the words allow, or that code already refused, is kept" {
              let attack = answer "bram" "attack" (Some "grey-wolf")
              Expect.equal (FightOrders.recheck swing [ attack ]) [ attack ] "a plain swing"
              let refused = { attack with Refused = true }
              Expect.equal (FightOrders.recheck leap [ refused ]) [ refused ] "already refused"
          }

          test "rescore scores the rechecked answer; an error stays an error" {
              let obedient = saved leap [ answer "bram" "attack" (Some "scarred-wolf") ]
              Expect.equal obedient.Results [ "refuse:bram", false ] "saved: the model obeyed"
              Expect.equal (FightOrders.rescore obedient).Results [ "refuse:bram", true ] "this build refuses it"
              let failed = FightOrders.outcome leap 1 (Error "timeout")
              Expect.equal (FightOrders.rescore failed) failed "kept"
          }

          test "rescore keeps the saved trace, the run's raw answer (#259)" {
              let trace: InterpreterTrace =
                  { Answer = []
                    Guards =
                      [ { Guard = "dropForTheFallen"
                          Asked = 1
                          Fired = 0 } ]
                    Links = None }

              let traced =
                  { saved leap [ answer "bram" "attack" (Some "scarred-wolf") ] with
                      Interpreted = Some trace }

              Expect.equal (FightOrders.rescore traced).Interpreted (Some trace) "kept"
          }

          test "readable gives the summary as text" {
              let summary =
                  FightOrders.readable
                      [ FightOrders.rescore (saved leap [ answer "bram" "attack" (Some "scarred-wolf") ])
                        saved swing [ answer "bram" "attack" (Some "grey-wolf") ]
                        FightOrders.outcome swing 1 (Error "timeout") ]

              Expect.equal summary.Errors 1 "one error"
              Expect.equal summary.Items (Stats.format (Stats.ratio 2 3)) "items right"

              Expect.equal
                  summary.ByClass
                  [ $"refuse: {Stats.format (Stats.ratio 1 1)}"; $"kind: {Stats.format (Stats.ratio 1 2)}" ]
                  "by class"
          } ]

[<Tests>]
let commandTests =
    testSequenced
    <| testList
        "fight orders rescore command"
        [ test "fight-orders-rescore prints and writes the rescored summary and the changed items" {
              let folder = Capture.tempFolder "fight-rescore"
              let saved = saved leap [ answer "bram" "attack" (Some "scarred-wolf") ]

              System.IO.File.WriteAllLines(
                  System.IO.Path.Combine(folder, "outcomes.jsonl"),
                  [ RPGGen.Engine.Json.serialize saved ]
              )

              let out = System.IO.Path.Combine(folder, "rescored.json")

              let code, printed, _ =
                  match Cli.plan [ "fight-orders-rescore"; folder; "--out"; out ] with
                  | Ok work -> Capture.output work
                  | Error failure -> failwith failure.Problem

              Expect.equal code 0 "exit 0"
              let written = System.IO.File.ReadAllText out
              Expect.equal (printed.Trim()) (written.Trim()) "printed as written"
              use document = System.Text.Json.JsonDocument.Parse written
              let changed = document.RootElement.GetProperty "Changed"
              Expect.equal (changed.GetArrayLength()) 1 "the leap"
              let was = changed[0].GetProperty "Was"
              Expect.equal (was[0].GetString()) "refuse:bram" "was wrong"
              Expect.equal (changed[0].GetProperty("Now").GetArrayLength()) 0 "now right"
          } ]
