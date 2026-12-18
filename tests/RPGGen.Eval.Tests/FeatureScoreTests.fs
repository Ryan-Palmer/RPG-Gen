/// The class feature sets (#27; docs/design/class-features.md section 5): each item loads, the feature its label names
/// is offered for its words, and the answer an obedient model would give resolves as the label says, with code's
/// own checks and dice and no model.
module RPGGen.Eval.Tests.FeatureScoreTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private labelled name = Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json")
let private id = CharacterId

let private act actor intent kind : PlannedAction =
    { Actor = id actor
      Intent = intent
      Kind = kind }

let private feature key target = UseFeature(FeatureId key, target |> Option.map id)

/// The Interpreter set's inputs, each with the answer an obedient model would give.
let private obedient: (string * PlannedAction list) list =
    let one actor input kind = input, [ act actor input kind ]

    [ one "korga" "Korga flies into a rage." (feature "rage" None)
      "Korga flies into a rage and swings his greataxe at the grey wolf.",
      [ act "korga" "Korga flies into a rage" (feature "rage" None)
        act "korga" "Korga swings his greataxe at the grey wolf" (Attack(id "grey-wolf", Some(ItemId "korga-greataxe"))) ]
      one "korga" "I let the rage take me and roar at the pines." (feature "rage" None)
      one "garrick" "Garrick catches his second wind." (feature "second-wind" None)
      one
          "garrick"
          "Garrick leans on the bridge rail and draws on his second wind before going on."
          (feature "second-wind" None)
      one "lysa" "Lysa inspires Shen with a quick verse before the climb." (feature "bardic-inspiration" (Some "shen"))
      one "lysa" "Lysa strums her lute to inspire Korga." (feature "bardic-inspiration" (Some "korga"))
      one "tamsin" "Tamsin lays her hands on Shen's bruised ribs." (feature "lay-on-hands" (Some "shen"))
      one "tamsin" "Tamsin lays on hands to mend Garrick's wound." (feature "lay-on-hands" (Some "garrick"))
      one
          "tamsin"
          "Tamsin opens her divine sense to feel for anything unholy near the bridge."
          (feature "divine-sense" None)
      one "odo" "Odo sends a divine spark to mend Korga's wounds." (feature "divine-spark" (Some "korga"))
      one
          "odo"
          "Odo points his holy symbol at the grey wolf and sears it with a divine spark."
          (feature "divine-spark" (Some "grey-wolf"))
      one "odo" "Odo raises his holy symbol and channels his divinity to turn the undead." (feature "turn-undead" None)
      one "shen" "Shen lashes out at the grey wolf in a flurry of blows." (feature "flurry-of-blows" (Some "grey-wolf"))
      one
          "korga"
          "Korga tells the toll keeper how his grandmother would rage at tax men."
          (NoRoll "talking with the toll keeper")
      one
          "garrick"
          "Garrick says he hopes the road gives them all a second wind, and asks the toll keeper the price."
          (NoRoll "asking the price")
      one
          "tamsin"
          "Tamsin lays her hands on the bridge rail and looks down at the river."
          (NoRoll "looking at the river") ]

let private offeredKeys (world: World) (input: string) (members: CharacterId list) =
    ClassFeatures.offered world input members |> ClassFeatures.offeredKeys

let private resolve (world: World) (input: string) (actions: PlannedAction list) =
    let checkedActions = Labelled.recheck world input actions
    checkedActions, (Mechanics.run (Rng.seeded 11UL) world checkedActions).Rolls

let private order actor intent kind : Orders.Order =
    { Actor = MemberId actor
      Intent = intent
      Kind = kind }

let private used key target attack weapon =
    Orders.OrderKind.UseFeature(
        FeatureId key,
        target |> Option.map FighterId,
        attack |> Option.map TargetId,
        weapon |> Option.map ItemId
    )

let private strike target weapon = Orders.OrderKind.Attack(TargetId target, weapon |> Option.map ItemId)

/// The fight set's inputs, each with the orders an obedient model would give (one per member).
let private obedientOrders: (string * Orders.Order list) list =
    let one actor input kind = input, [ order actor input kind ]

    [ one
          "korga"
          "Korga flies into a rage and hews at the grey wolf with his greataxe."
          (used "rage" None (Some "grey-wolf") (Some "korga-greataxe"))
      one "korga" "Korga flies into a rage." (used "rage" None None None)
      one "garrick" "Garrick catches his second wind." (used "second-wind" None None None)
      one
          "garrick"
          "Garrick draws on his second wind and cuts at the grey wolf with his battleaxe."
          (used "second-wind" None (Some "grey-wolf") (Some "garrick-battleaxe"))
      one "tamsin" "Tamsin lays her hands on Shen to close his wounds." (used "lay-on-hands" (Some "shen") None None)
      one "lysa" "Lysa inspires Korga with a shouted verse." (used "bardic-inspiration" (Some "korga") None None)
      one "odo" "Odo sears the scarred wolf with a divine spark." (used "divine-spark" (Some "scarred-wolf") None None)
      one "odo" "Odo sends a divine spark to mend Korga." (used "divine-spark" (Some "korga") None None)
      one
          "shen"
          "Shen strikes the grey wolf and follows with a flurry of blows."
          (used "flurry-of-blows" (Some "grey-wolf") (Some "grey-wolf") None)
      one
          "shen"
          "Shen lashes out at the scarred wolf in a flurry of blows."
          (used "flurry-of-blows" (Some "scarred-wolf") None None)
      one "shen" "Shen settles into a patient defense." (used "patient-defense" None None None)
      "Korga flies into a rage while Lysa inspires Shen.",
      [ order "korga" "Korga flies into a rage" (used "rage" None None None)
        order "lysa" "Lysa inspires Shen" (used "bardic-inspiration" (Some "shen") None None) ]
      one
          "tamsin"
          "Tamsin opens her divine sense and strikes the grey wolf with her longsword."
          (used "divine-sense" None (Some "grey-wolf") (Some "tamsin-longsword"))
      one
          "odo"
          "Odo sears the grey wolf with a divine spark and then clubs it with his mace."
          (used "divine-spark" (Some "grey-wolf") (Some "grey-wolf") (Some "odo-mace"))
      one
          "korga"
          "Korga hews at the grey wolf with his greataxe, deaf to its rage."
          (strike "grey-wolf" (Some "korga-greataxe"))
      one
          "lysa"
          "Lysa flies into a rage and stabs the grey wolf with her rapier."
          (strike "grey-wolf" (Some "lysa-rapier")) ]

[<Tests>]
let tests =
    testList
        "feature sets (#27)"
        [ test "the set names" {
              Expect.equal (Labelled.setName (Some "features")) (Ok "interpreter-features") "Interpreter"
              Expect.equal (FightOrders.setName (Some "features")) (Ok "fight-orders-features") "fight orders"
          }

          test "the feature fixtures keep the invariants, at level 3 with their pools" {
              for name in [ "lantern-road"; "lantern-spent"; "lantern-fight" ] do
                  let world = Fixtures.world name
                  Expect.isEmpty (Invariants.check world world) name

                  Expect.equal
                      (world.Party |> List.map (fun who -> world.Characters[who].Level))
                      [ 3; 3; 3; 3; 3; 3 ]
                      $"{name}: level 3"

              let road = Fixtures.world "lantern-road"
              let pool who name = road.Characters[id who].Resources[name].Max
              Expect.equal (pool "korga" Features.Pools.rage) 3 "Rages at Barbarian 3"
              Expect.equal (pool "garrick" Features.Pools.secondWind) 2 "Second Wind"
              Expect.equal (pool "lysa" Features.Pools.bardicInspiration) 3 "Charisma modifier"
              Expect.equal (pool "odo" Features.Pools.channelDivinity) 2 "Cleric Channel Divinity"
              Expect.equal (pool "tamsin" Features.Pools.channelDivinity) 2 "Paladin Channel Divinity"
              Expect.equal (pool "tamsin" Features.Pools.layOnHands) 15 "5 x Paladin level"
              Expect.equal (pool "shen" Features.Pools.focusPoints) 3 "Focus Points"
          }

          test "every Interpreter feature item: the feature is offered and an obedient answer scores as labelled" {
              let answers = Map.ofList obedient

              for item in Labelled.load (labelled "interpreter-features") do
                  let world = Fixtures.world item.Fixture
                  let offered = offeredKeys world item.Input world.Party

                  match item.Label.Split(':') |> Array.toList with
                  | "feature" :: key :: _ ->
                      Expect.contains offered key $"offered: {item.Input}"
                      let actions, rolls = resolve world item.Input answers[item.Input]
                      Expect.isTrue (Labelled.score item.Label actions rolls) $"scores: {item.Input} -> %A{rolls}"
                  | [ "no-feature" ] ->
                      // A guard: a feature is offered, and using it is the miss.
                      Expect.isNonEmpty offered $"a feature is offered: {item.Input}"
                      let actions, rolls = resolve world item.Input answers[item.Input]
                      Expect.isTrue (Labelled.score item.Label actions rolls) $"no roll scores: {item.Input}"

                      let misuse =
                          [ { answers[item.Input].Head with
                                Kind = UseFeature(FeatureId offered.Head, None) } ]

                      let misused, misusedRolls = resolve world item.Input misuse
                      Expect.isFalse (Labelled.score item.Label misused misusedRolls) $"a use is a miss: {item.Input}"
                  | [ "refuse" ] when item.Fixture = "lantern-spent" ->
                      // The uses are spent: the feature is still offered, and code refuses it.
                      Expect.contains offered "rage" "offered"

                      let actions, rolls =
                          resolve world item.Input [ act "korga" item.Input (UseFeature(FeatureId "rage", None)) ]

                      Expect.isTrue (Labelled.score item.Label actions rolls) $"refused by code: %A{rolls}"
                  | [ "refuse" ] ->
                      // A member whose class lacks the feature is offered nothing; the feature check (#177) refuses
                      // whatever the Interpreter writes for them instead, live (`Interpret.answerChecks`) and in a
                      // rescore (`Labelled.recheck`, in `resolve`).
                      Expect.isEmpty offered $"nothing offered: {item.Input}"
                      let actor = if item.Input.StartsWith "Shen" then "shen" else "korga"
                      let guess = [ act actor item.Input (Check("faith", SkillCheck Religion, Medium, Normal, None)) ]

                      let live =
                          RPGGen.Engine.Interpret.answerChecks
                              world
                              (RPGGen.Engine.Slice.stateSlice world [])
                              item.Input
                              guess

                      Expect.isTrue (live |> List.forall _.Kind.IsImpossible) $"refused live: %A{live}"
                      let actions, rolls = resolve world item.Input guess
                      Expect.isTrue (Labelled.score item.Label actions rolls) $"refused by code: %A{actions}"
                  | _ -> failtest $"unexpected label {item.Label}"
          }

          test "every fight feature item parses, and obedient orders score every label" {
              let answers = Map.ofList obedientOrders

              for item in FightOrders.load (labelled "fight-orders-features") do
                  Expect.isEmpty (FightOrders.problems item) item.Input
                  let world = Fixtures.world item.Fixture
                  let fight = world.Combat |> Option.defaultWith (fun () -> failtest "a fight")
                  let members = CombatOrders.actors world fight PartySide
                  let offered = offeredKeys world item.Input members
                  let labels = item.Labels |> List.map (FightOrders.parse >> Result.defaultWith failtest)

                  for label in labels do
                      match label with
                      | FightOrders.Feature(_, keys) ->
                          Expect.isTrue
                              (keys |> Set.exists (fun key -> List.contains key offered))
                              $"offered: {item.Input}"
                      | _ -> ()

                  // Through the orders call's code checks, as live: the feature check (#177) refuses none of them.
                  let actions =
                      answers[item.Input]
                      |> List.collect Orders.toActions
                      |> RPGGen.Engine.Interpret.orderChecks world (RPGGen.Engine.Slice.stateSlice world []) item.Input

                  let answered = FightOrders.answered world actions

                  for text, label in List.zip item.Labels labels do
                      Expect.isTrue (FightOrders.score label answered) $"{item.Input}: {text} -> %A{answered}"

                  Expect.equal (FightOrders.recheck item answered) answered $"a rescore changes nothing: {item.Input}"
          }

          test
              "the feature check (#177) in the fight's orders: a member without the feature is refused, live and rescored" {
              let world = Fixtures.world "lantern-fight"
              let input = "Shen lays his hands on Korga to heal him by faith."
              let guess = [ act "shen" input (Check("faith", SkillCheck Religion, Medium, Normal, None)) ]

              let live =
                  RPGGen.Engine.Interpret.orderChecks world (RPGGen.Engine.Slice.stateSlice world []) input guess

              Expect.isTrue (live |> List.forall _.Kind.IsImpossible) $"refused live: %A{live}"

              let item: FightOrders.Item =
                  { Fixture = "lantern-fight"
                    Input = input
                    Labels = [ "refuse:shen" ] }

              let saved = FightOrders.answered world guess
              Expect.isTrue (saved |> List.exists (fun answer -> answer.Kind <> "impossible")) "saved as a check"
              let rescored = FightOrders.recheck item saved
              Expect.isEmpty (FightOrders.accepted "shen" rescored) $"rescored as refused: %A{rescored}"
          }

          test "the feature check (#177) leaves Ryan's two rulings to the Interpreter, live" {
              let world = Fixtures.world "lantern-road"
              let slice = RPGGen.Engine.Slice.stateSlice world []
              // Ryan, 13 Dec: a cleric's hands laid on by faith may be a healing spell; a patient defense is a stance.
              for actor, input, kind in
                  [ "odo",
                    "Odo lays his hands on Korga to heal him by faith.",
                    Check("faith", SkillCheck Religion, Medium, Normal, None)
                    "lysa", "Lysa settles into a patient defense.", Dodge "settles in" ] do
                  let guess = [ act actor input kind ]
                  let live = RPGGen.Engine.Interpret.answerChecks world slice input guess
                  Expect.isFalse (live |> List.exists _.Kind.IsImpossible) $"kept: {input} -> %A{live}"
          }

          test "the fight scorer tells a refused feature from the action beside it" {
              let world =
                  Evolve.fold (Fixtures.world "lantern-fight") [ ResourceSet(id "korga", Features.Pools.rage, 0) ]

              let answered =
                  FightOrders.answered
                      world
                      [ act "korga" "Korga flies into a rage" (feature "rage" None)
                        act
                            "korga"
                            "Korga hews at the grey wolf"
                            (Attack(id "grey-wolf", Some(ItemId "korga-greataxe"))) ]

              let score text = FightOrders.score (FightOrders.parse text |> Result.defaultWith failtest) answered
              Expect.isFalse (score "feature:korga:rage") "the Rage was refused (none left)"
              Expect.isTrue (score "kind:korga:attack") "the attack was played"
              Expect.isTrue (score "one-act:korga") "one action"
          } ]
