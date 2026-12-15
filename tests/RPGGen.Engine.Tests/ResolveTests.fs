/// The resolve step's bookkeeping, without a model: page timings and counts.
module RPGGen.Engine.Tests.ResolveTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private call agent resampled : Llm.CallRecord =
    { Agent = agent
      Seconds = 1.0
      FirstTokenSeconds = None
      InputTokens = None
      OutputTokens = None
      Resampled = resampled
      Salvaged = false }

let private resolution: Resolution =
    { Beat = "beat"
      Time = Moments 6
      Ops = []
      Illustration = { Shot = "shot"; Mood = "mood" }
      Summary = "summary" }

let private applied: Pipeline.Attempt =
    { Resolution = resolution
      World = Evolve.empty
      Events = []
      Rejected = []
      RestDropped = []
      FallDropped = []
      ShapeDropped = []
      RuleDropped = []
      PriceFixed = [] }

let private resolved (repairCall: Llm.CallRecord option) : Pipeline.Resolved =
    { Resolution = resolution
      World = Evolve.empty
      Events = []
      Rejected = []
      RestDropped = []
      FallDropped = []
      ShapeDropped = []
      RuleDropped = []
      PriceFixed = []
      SlipDropped = []
      FitAsked = 0
      FitRefused = []
      FitDropped = []
      HarmDropped = []
      XpDropped = []
      ProneDropped = []
      Repaired = repairCall.IsSome
      FirstOps = []
      First = applied
      ResolveCall = call "resolve" false
      RepairCall = repairCall
      RepairSeconds = repairCall |> Option.map _.Seconds |> Option.defaultValue 0.0
      SettleCalls = []
      MoveChecks = []
      MoveMade = false
      Cost = None }

/// The fixture world of the Core tests is not visible here: the compass opening will do.
let private world =
    match Setup.opening Samples.compass with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error errors -> failwithf "%A" errors

let private context () : Decide.Ctx =
    { Rng = Rng.fixedRolls [ 4 ]
      AttackedThisPage = Set.empty
      MayStopFighting = Set.empty
      Budget = Decide.Budget.Unchecked }

let private answer ops = { resolution with Ops = ops }

/// `Pipeline.attempt` on a page whose mechanics rolled nothing: `world` before and after them.
let private attempt context (world: World) (rested: bool) raw =
    let mechanics: Mechanics.Outcome =
        { World = world
          Rolls = []
          Events = []
          Attacked = Set.empty
          Rested = rested }

    Pipeline.attempt context world mechanics None [] "" raw

[<Tests>]
let tests =
    testList
        "resolve bookkeeping"
        [ test "resampled counts the repair call too" {
              let timings repairCall = Pipeline.pageTimings (call "interpret" false) [] (resolved repairCall) None 3.0

              Expect.equal (timings (Some(call "repair" true))).["resampled"] 1.0 "a resampled repair"
              Expect.equal (timings (Some(call "repair" false))).["resampled"] 0.0 "a clean repair"
              Expect.equal (timings None).["resampled"] 0.0 "no repair"
              Expect.equal (timings (Some(call "repair" true))).["repair"] 1.0 "the repair's seconds"
          }

          test "resampled counts every structured call that was resampled" {
              let timings =
                  Pipeline.pageTimings
                      (call "interpret" true)
                      [ call "objects" true; call "restadded" false ]
                      { resolved None with
                          ResolveCall = call "resolve" true }
                      None
                      3.0

              Expect.equal timings["resampled"] 3.0 "interpret, resolve, objects"
              Expect.equal timings["restadded"] 1.0 "the marker"
          }

          test "salvaged counts the structured calls whose loop was salvaged (#187)" {
              let salvaged agent = { call agent true with Salvaged = true }

              let timings repairCall =
                  Pipeline.pageTimings
                      (call "interpret" false)
                      [ call "objects" true ]
                      { resolved repairCall with
                          ResolveCall = salvaged "resolve" }
                      None
                      3.0

              Expect.equal (timings None).["salvaged"] 1.0 "the Resolver's answer"
              Expect.equal (timings (Some(salvaged "repair"))).["salvaged"] 2.0 "and its repair"
              Expect.equal (timings None).["resampled"] 2.0 "a salvaged call was resampled too"
          }

          test
              "a Damage op beside the same character's Fall is dropped: neither requested nor rejected, counted as falldropped" {
              let mira = CharacterId "mira"
              let fall = Fall(mira, 30, "slipped from the cliff")

              let first =
                  attempt (context ()) world false (answer [ fall; Damage(mira, "the fall", Deadly, Bludgeoning) ])

              Expect.equal first.Resolution.Ops [ fall ] "only the fall is requested"
              Expect.equal first.FallDropped [ Damage(mira, "the fall", Deadly, Bludgeoning) ] "dropped by code"
              Expect.isEmpty first.Rejected "no rule rejected anything"

              let timings =
                  Pipeline.pageTimings
                      (call "interpret" false)
                      []
                      { resolved None with
                          FallDropped = first.FallDropped }
                      None
                      1.0

              Expect.equal timings["falldropped"] 1.0 "the count marker"
          }

          test "on a page with a cost a DestroyItem of carried gear is rejected, so the repair pass rewrites it (#30)" {
              let mira = CharacterId "mira"
              let carried = world.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy mira)
              let destroy = DestroyItem(carried.Id, "lost to the tide")
              let fact = SetFact("tide", "in")

              let mechanics: Mechanics.Outcome =
                  { World = world
                    Rolls = []
                    Events = []
                    Attacked = Set.empty
                    Rested = false }

              let costly =
                  Pipeline.attempt (context ()) world mechanics (Some LostGear) [] "" (answer [ destroy; fact ])

              Expect.equal costly.Resolution.Ops [ destroy; fact ] "both were requested"
              Expect.equal (costly.Rejected |> List.map _.Op) [ destroy ] "the destroy is a rejection: a repair follows"
              Expect.isFalse (costly.Events |> List.exists _.IsItemDestroyed) "and nothing is destroyed"
              Expect.isTrue (costly.Events |> List.exists _.IsFactSet) "the rest is applied"

              let free = Pipeline.attempt (context ()) world mechanics None [] "" (answer [ destroy; fact ])
              Expect.isEmpty free.Rejected "with no cost the op is the Resolver's to make"
              Expect.isTrue (free.Events |> List.exists _.IsItemDestroyed) "and it is applied"
          }

          test "on a page with a cost a condition that the fit question refused is rejected: a repair follows (round 5)" {
              let who = world.Party.Head
              let forced = AddCondition(who, Poisoned, Some 60)
              let fair = AddCondition(who, Prone, None)
              let fact = SetFact("tide", "in")

              let mechanics: Mechanics.Outcome =
                  { World = world
                    Rolls = []
                    Events = []
                    Attacked = Set.empty
                    Rested = false }

              let asked = answer [ forced; fair; fact ]
              let first = Pipeline.attempt (context ()) world mechanics (Some WorsePosition) [ forced ] "" asked
              Expect.equal first.Resolution.Ops [ forced; fair; fact ] "all three were requested"
              Expect.equal (first.Rejected |> List.map _.Op) [ forced ] "the unfit condition is a rejection"
              Expect.equal (first.Rejected |> List.collect _.Errors) [ Rulings.fitReason ] "with the way out"
              Expect.isFalse (first.World.Characters[who].Conditions.ContainsKey Poisoned) "it is not applied"
              Expect.isTrue (first.World.Characters[who].Conditions.ContainsKey Prone) "the fitting one is"
              Expect.isTrue (first.Events |> List.exists _.IsFactSet) "and so is the rest"

              let kept = Pipeline.attempt (context ()) world mechanics (Some WorsePosition) [] "" asked
              Expect.isEmpty kept.Rejected "nothing unfit: nothing rejected"
              Expect.isTrue (kept.World.Characters[who].Conditions.ContainsKey Poisoned) "and the condition is applied"
          }

          test "a MoveParty to where the party is is dropped: neither requested nor rejected, counted as shapedropped" {
              let here = MoveParty world.PartyLocation
              let first = attempt (context ()) world false (answer [ here; SetFact("tide", "out") ])

              Expect.equal first.Resolution.Ops [ SetFact("tide", "out") ] "requested: the op that was applied"
              Expect.isEmpty first.Rejected "no rule rejected anything"
              Expect.equal first.ShapeDropped [ here ] "dropped by code"

              let timings =
                  Pipeline.pageTimings
                      (call "interpret" false)
                      []
                      { resolved None with
                          ShapeDropped = first.ShapeDropped }
                      None
                      1.0

              Expect.equal timings["shapedropped"] 1.0 "the count marker"
          }

          test "after a rest, AdvanceTime is dropped: neither requested nor rejected, counted as restdropped" {
              let first = attempt (context ()) world true (answer [ AdvanceTime 480; SetFact("camp", "made") ])

              Expect.equal first.Resolution.Ops [ SetFact("camp", "made") ] "requested: the op that was applied"
              Expect.isEmpty first.Rejected "no rule rejected anything"
              Expect.equal first.RestDropped [ AdvanceTime 480 ] "dropped by code"

              let timings =
                  Pipeline.pageTimings
                      (call "interpret" false)
                      []
                      { resolved None with
                          RestDropped = first.RestDropped }
                      None
                      1.0

              Expect.equal timings["restdropped"] 1.0 "the count marker"

              let unrested = attempt (context ()) world false (answer [ AdvanceTime 480 ])
              Expect.equal (unrested.Resolution.Ops, unrested.RestDropped) ([ AdvanceTime 480 ], []) "no rest: kept"
          }

          test
              "the page's time passes before its ops: a running condition ends, a new one starts at the page's end (#1)" {
              let mira = CharacterId "mira"

              let stunned =
                  Evolve.fold world [ ConditionAdded(mira, Stunned, Some(GameTime(World.minutes world.Clock + 1))) ]

              let page =
                  attempt
                      (context ())
                      stunned
                      false
                      { answer [ AddCondition(mira, Poisoned, Some 1) ] with
                          Time = Minutes 1 }

              Expect.equal
                  page.Events
                  [ TimeAdvanced 1
                    ConditionRemoved(mira, Stunned)
                    ConditionAdded(mira, Poisoned, Some(GameTime(World.minutes world.Clock + 2))) ]
                  "time, the stun ends, then the poison for a minute from now"

              let moments = attempt (context ()) world false (answer [])
              Expect.equal moments.Events [ SecondsPassed 6 ] "the shortest page still moves the clock"

              let rested = attempt (context ()) world true { answer [] with Time = Hours 8 }
              Expect.isEmpty rested.Events "a rest page keeps the rest's time"
          }

          test "a round timer carried to the clock at a fight's end is no page fact (#142)" {
              let mira = CharacterId "mira"
              let poisoned = Evolve.fold world [ ConditionAdded(mira, Poisoned, None) ]

              let carried =
                  [ SecondsPassed 12; ConditionTimed(mira, Poisoned, GameTime 1062); FightEnded FightEnd.Won ]

              Expect.equal
                  (Prompts.facts poisoned (Evolve.fold poisoned carried) carried)
                  [ "the fight is won" ]
                  "Mira is not Poisoned again"
          }

          test "a kept repair brings its own dropped list" {
              // The first answer drops one AdvanceTime and has one op the rules reject; the repair drops two and has
              // none rejected.
              let first = attempt (context ()) world true (answer [ AdvanceTime 480; SetFact("!!!", "x") ])

              let repair =
                  attempt (context ()) world true (answer [ AdvanceTime 480; AdvanceTime 60; SetFact("camp", "made") ])

              Expect.equal first.Rejected.Length 1 "the bad fact key"
              let kept = Pipeline.better first repair
              Expect.isTrue (obj.ReferenceEquals(kept, repair)) "the repair is better"
              Expect.equal kept.RestDropped [ AdvanceTime 480; AdvanceTime 60 ] "its own dropped ops, not the first's"

              Expect.isTrue
                  (obj.ReferenceEquals(Pipeline.better repair first, repair))
                  "and the first is not better than it"
          } ]
