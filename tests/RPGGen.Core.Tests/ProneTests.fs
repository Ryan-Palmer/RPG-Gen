/// Prone, as in the rules (#87, Ryan 9 Dec; settles #5): a prone character stands up as part of their next action;
/// in a fight that costs half their movement; a downed character stays Prone (#94).
module RPGGen.Core.Tests.ProneTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private wolfId = CharacterId "wolf"

let private update id (change: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

let private withConditions id (conditions: Condition list) =
    update id (fun character ->
        { character with
            Conditions = conditions |> List.map (fun condition -> condition, None) |> Map.ofList })

/// The fixture with the wolf hostile and Mira lying Prone.
let private fallen =
    Evolve.fold world [ AttitudeChanged(wolfId, Hostile) ] |> withConditions miraId [ Prone ]

let private act kind : PlannedAction =
    { Actor = miraId
      Intent = "Mira goes for the wolf"
      Kind = kind }

let private shortsword (current: World) =
    World.itemsHeldBy miraId current |> List.find (fun item -> item.Kind.IsWeapon) |> _.Id

let private prone (current: World) = current.Characters[miraId].Conditions.ContainsKey Prone

let private run rolls current actions = Mechanics.run (Rng.fixedRolls rolls) current actions

let private fighting zone (current: World) =
    Evolve.fold
        current
        [ FightBegan
              { Round = 1
                Order =
                  [ { Id = miraId
                      Side = PartySide
                      Initiative = 20
                      Zone = None }
                    { Id = wolfId
                      Side = FoeSide
                      Initiative = 10
                      Zone = Some zone } ]
                Timers = []
                StartedOnPage = 3
                Fled = None
                Edges = None } ]

let private dice (rolls: (CharacterId * int list) list) =
    let streams = rolls |> List.map (fun (id, values) -> id, Rng.fixedRolls values) |> Map.ofList
    fun id -> streams.TryFind id |> Option.defaultWith (fun () -> failtestf "no dice for %A" id)

let private genKind (current: World) =
    Gen.elements
        [ NoRoll "looks about"
          Check("climbs", SkillCheck Athletics, Medium, Normal, None)
          Contest(SkillCheck Athletics, wolfId, SkillCheck Athletics)
          Attack(wolfId, Some(shortsword current))
          Attack(CharacterId "nobody", None)
          TakeRest ShortRest
          Impossible "flies"
          Dodge "on guard" ]

[<Tests>]
let tests =
    testList
        "prone"
        [ test "a prone character stands up as part of their next action, and rolls standing" {
              let outcome = run [ 15; 3 ] fallen [ act (Attack(wolfId, Some(shortsword fallen))) ]
              Expect.equal outcome.Events.Head (ConditionRemoved(miraId, Prone)) "up first"
              Expect.isFalse (prone outcome.World) "on her feet"

              match outcome.Rolls with
              | [ Attacked(_, _, _, d20, _, _, _, _) ] ->
                  Expect.equal d20.Advantage Normal "no Disadvantage from Prone"
                  Expect.equal d20.Faces [ 15 ] "one die"
              | other -> failtestf "%A" other

              let looked = run [] fallen [ act (NoRoll "looks about") ]
              Expect.isFalse (prone looked.World) "any act stands her up"
          }

          test "an impossible or refused act, or a rest, does not stand her up a second time" {
              let impossible = run [] fallen [ act (Impossible "flies") ]
              Expect.isTrue (prone impossible.World) "impossible"
              Expect.isEmpty impossible.Events "no event"

              let refused = run [] fallen [ act (Attack(CharacterId "nobody", None)) ]
              Expect.isTrue (prone refused.World) "refused"
              Expect.isEmpty refused.Events "no event"

              let rested = run [ 4; 4; 4; 4 ] fallen [ act (TakeRest ShortRest) ]
              let removals = rested.Events |> List.filter ((=) (ConditionRemoved(miraId, Prone)))
              Expect.equal removals.Length 1 "the rest stands her up, once"
          }

          test "a downed or stunned character stays Prone (#94)" {
              let down =
                  fallen
                  |> update miraId (fun mira ->
                      { mira with
                          Life = Down
                          Hp = { mira.Hp with Current = 0 }
                          Conditions = Map [ Unconscious, None; Prone, None ] })

              Expect.isTrue (prone (run [] down [ act (NoRoll "groans") ]).World) "down"
              let stunned = fallen |> withConditions miraId [ Prone; Stunned ]
              Expect.isTrue (prone (run [] stunned [ act (NoRoll "sways") ]).World) "stunned"
          }

          test "AddCondition Prone has no timer: its minutes are ignored, 0 included (#5)" {
              let decide op = Decide.decide (ctx [ 1 ]) world op

              for minutes in [ Some 0; Some 10; None ] do
                  Expect.equal
                      (decide (AddCondition(miraId, Prone, minutes)))
                      (Ok [ ConditionAdded(miraId, Prone, None) ])
                      $"minutes {minutes}"

              // Other conditions get code's duration when no minutes are given (#138).
              Expect.equal
                  (decide (AddCondition(miraId, Poisoned, Some 0)))
                  (Ok [ ConditionAdded(miraId, Poisoned, Some(GameTime(World.minutes world.Clock + 60))) ])
                  "Poisoned for 0 minutes: an hour"

              let inFight = fighting Near world
              let after, _ = apply inFight [ AddCondition(wolfId, Prone, Some 1) ]
              Expect.isEmpty (after.Combat |> Option.map _.Timers |> Option.defaultValue []) "no round timer in a fight"
          }

          test "in a fight, standing costs half the movement: from Near she closes and cannot strike" {
              let blade = Some(shortsword fallen)
              let near = fighting Near fallen

              let outcome =
                  Round.round (dice [ miraId, []; wolfId, [ 2 ] ]) Set.empty near [ act (Attack(wolfId, blade)) ]

              Expect.equal
                  (outcome.Events |> List.take 2)
                  [ ConditionRemoved(miraId, Prone); ZoneChanged(wolfId, Close) ]
                  "up, then in"

              match outcome.Rolls with
              | Closed(who, toward, Close) :: _ ->
                  Expect.equal (who, toward) (miraId, wolfId) "the turn is spent closing"
              | other -> failtestf "%A" other

              let close = fighting Close fallen

              let struck =
                  Round.round
                      (dice [ miraId, [ 15; 3 ]; wolfId, [ 2 ] ])
                      Set.empty
                      close
                      [ act (Attack(wolfId, blade)) ]

              Expect.equal struck.Events.Head (ConditionRemoved(miraId, Prone)) "up first"

              match struck.Rolls with
              | Attacked(_, _, _, d20, _, _, _, _) :: _ ->
                  Expect.equal d20.Advantage Normal "a Close foe: she stands and strikes"
              | other -> failtestf "%A" other

              let rested =
                  Round.round (dice [ miraId, []; wolfId, [ 2 ] ]) Set.empty close [ act (TakeRest ShortRest) ]

              Expect.isTrue (prone rested.World) "a refused turn leaves her lying"
          }

          testProperty "a prone actor ends the page standing exactly when an act of theirs was played"
          <| Prop.forAll (Arb.fromGen (Gen.listOfLength 2 (genKind fallen))) (fun kinds ->
              let outcome = run (List.replicate 40 10) fallen (kinds |> List.map act)

              let played =
                  outcome.Rolls
                  |> List.exists (function
                      | Refused _ -> false
                      | _ -> true)

              Expect.equal (prone outcome.World) (not played) $"{kinds}"
              Expect.isEmpty (Invariants.check fallen outcome.World) "the world stays sound") ]
