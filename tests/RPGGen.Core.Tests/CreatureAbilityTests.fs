/// What a creature's stat block gives it beyond its attack lines (#346, docs/design/creature-abilities.md), as the SRD
/// 5.2.1 has it.
module RPGGen.Core.Tests.CreatureAbilityTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private greyId = CharacterId "grey-wolf"
let private zombieId = CharacterId "zombie"
let private skeletonId = CharacterId "skeleton"
let private bearId = CharacterId "bear"

let private arena =
    let built, _ =
        apply
            world
            [ npc "Grey Wolf" (Some "wolf")
              npc "Zombie" (Some "zombie")
              npc "Skeleton" (Some "skeleton")
              npc "Bear" (Some "brown-bear") ]

    [ wolfId; greyId; zombieId; skeletonId; bearId ]
    |> List.map (fun id -> AttitudeChanged(id, Hostile))
    |> Evolve.fold built

let private withHp id hp (current: World) =
    { current with
        Characters =
            current.Characters.Change(
                id,
                Option.map (fun character ->
                    { character with
                        Hp =
                            { character.Hp with
                                Current = hp
                                Max = max hp character.Hp.Max } })
            ) }

/// A fight of these foes, each in a zone, who act in this order before Mira and Bram.
let private against foes (current: World) =
    let order =
        (foes
         |> List.mapi (fun index (id, zone) ->
             { Id = id
               Side = FoeSide
               Initiative = 20 - index
               Zone = Some zone }))
        @ [ for id in [ miraId; bramId ] ->
                { Id = id
                  Side = PartySide
                  Initiative = 5
                  Zone = None } ]

    Evolve.fold
        current
        [ FightBegan
              { Round = 1
                Order = order
                Timers = []
                StartedOnPage = 3
                Fled = None } ]

let private strikes foe target : PlannedAction =
    { Actor = foe
      Intent = "strikes"
      Kind = Attack(target, None) }

/// One round with these foes' orders, each foe's dice fixed; the party has no orders.
let private roundOf difficulty dice orders (current: World) =
    let streams = dice |> List.map (fun (id, rolls) -> id, Rng.fixedRolls rolls) |> Map.ofList

    Round.roundWith difficulty (fun id -> streams[id]) Set.empty current orders

let private attacks (outcome: RoundOutcome) =
    outcome.Rolls
    |> List.choose (function
        | Attacked(_, target, line, roll, _, hit, _, _) -> Some(target, line, roll.Advantage, hit)
        | _ -> None)

let private hard = Some StoryDifficulty.Hard
let private prone id (current: World) = current.Characters[id].Conditions.ContainsKey Prone

/// The wound a blow of `amount` deals to `id`, with the given die for any save.
let private wound id critical amount kind rolls (current: World) =
    let events =
        Harm.damageRolled (Rng.fixedRolls rolls) current critical current.Characters[id] amount kind "a blow"

    events, (Evolve.fold current events).Characters[id]

[<Tests>]
let blocks =
    test "the traits of the stat blocks (SRD 5.2.1)" {
        let found =
            Srd.statBlocks
            |> List.filter (fun block -> not block.Traits.IsEmpty)
            |> List.map (fun block -> block.Key, block.Traits)

        Expect.equal
            found
            [ "skeleton", [ Srd.Vulnerable Bludgeoning; Srd.Immune DamageType.Poison ]
              "zombie", [ Srd.UndeadFortitude; Srd.Immune DamageType.Poison ]
              "brown-bear", [ Srd.KnocksProne "Claw" ]
              "giant-rat", [ Srd.PackTactics ]
              "wolf", [ Srd.PackTactics; Srd.KnocksProne "Bite" ] ]
            "each as its block says"

        for block in Srd.statBlocks do
            for it in block.Traits do
                match it with
                | Srd.KnocksProne line ->
                    Expect.contains (block.Attacks |> List.map _.Name) line $"{block.Key} has the line"
                | _ -> ()
    }

[<Tests>]
let knocksProne =
    testList
        "a hit that knocks its target Prone"
        [ test "a wolf's bite does, and a miss does not" {
              let fight = arena |> withHp bramId 30 |> against [ wolfId, Close ]
              let bitten = roundOf None [ wolfId, [ 18; 3 ] ] [ strikes wolfId bramId ] fight
              Expect.isTrue (prone bramId bitten.World) "bitten"
              Expect.contains bitten.Events (ConditionAdded(bramId, Prone, None)) "told as an event"

              let missed = roundOf None [ wolfId, [ 2 ] ] [ strikes wolfId bramId ] fight
              Expect.isFalse (prone bramId missed.World) "missed"
          }

          test "a hero already Prone is not knocked down again, and the next bite has Advantage" {
              let fight = arena |> withHp bramId 40 |> against [ wolfId, Close; greyId, Close ]

              let both =
                  roundOf
                      None
                      [ wolfId, [ 18; 3 ]; greyId, [ 2; 18; 3 ] ]
                      [ strikes wolfId bramId; strikes greyId bramId ]
                      fight

              Expect.equal (attacks both |> List.map (fun (_, _, how, _) -> how)) [ Normal; Advantage ] "the second"

              Expect.hasLength
                  (both.Events |> List.filter (fun event -> event = ConditionAdded(bramId, Prone, None)))
                  1
                  "once"
          }

          test "a bite that fells the hero adds no condition of its own" {
              let fight = arena |> withHp miraId 3 |> against [ wolfId, Close ]
              let felled = roundOf None [ wolfId, [ 18; 3 ]; miraId, [ 12 ] ] [ strikes wolfId miraId ] fight
              Expect.equal (mira' felled.World).Life Down "down"

              Expect.hasLength
                  (felled.Events |> List.filter (fun event -> event = ConditionAdded(miraId, Prone, None)))
                  1
                  "the fall's own"
          } ]

[<Tests>]
let pressHome =
    testList
        "Pack Tactics and Multiattack are played at Hard only"
        [ test "Pack Tactics: Advantage while another able foe is Close" {
              let advantage difficulty foes =
                  let dice = [ wolfId, [ 2; 3 ]; greyId, [ 2; 3 ] ]
                  let order = [ strikes wolfId bramId ]
                  let outcome = arena |> against foes |> roundOf difficulty dice order
                  let _, _, how, _ = (attacks outcome).Head
                  how

              Expect.equal (advantage hard [ wolfId, Close; greyId, Close ]) Advantage "side by side"
              Expect.equal (advantage hard [ wolfId, Near; greyId, Close ]) Advantage "moving in beside it"
              Expect.equal (advantage hard [ wolfId, Close; greyId, Near ]) Normal "the other is not there yet"
              Expect.equal (advantage hard [ wolfId, Close ]) Normal "alone"

              for difficulty in [ None; Some StoryDifficulty.Gentle; Some StoryDifficulty.Normal ] do
                  Expect.equal (advantage difficulty [ wolfId, Close; greyId, Close ]) Normal $"{difficulty}"
          }

          test "Pack Tactics: an ally who cannot act does not count" {
              let stunned = Evolve.fold arena [ ConditionAdded(greyId, Stunned, None) ]

              let outcome =
                  stunned
                  |> against [ wolfId, Close; greyId, Close ]
                  |> roundOf hard [ wolfId, [ 2 ] ] [ strikes wolfId bramId ]

              let _, _, how, _ = (attacks outcome).Head
              Expect.equal how Normal "one d20"
          }

          test "a bear bites and claws, and the claw knocks its target down" {
              let fight = arena |> withHp bramId 40 |> against [ bearId, Close ]
              let mauled = roundOf hard [ bearId, [ 18; 3; 18; 2 ] ] [ strikes bearId bramId ] fight

              Expect.equal
                  (attacks mauled |> List.map (fun (_, line, _, hit) -> line, hit))
                  [ "Bite", true; "Claw", true ]
                  "both"

              Expect.isTrue (prone bramId mauled.World) "the claw"

              let missed =
                  arena
                  |> withHp bramId 40
                  |> against [ bearId, Near ]
                  |> roundOf hard [ bearId, [ 2; 18; 2 ] ] [ strikes bearId bramId ]

              Expect.equal
                  (attacks missed |> List.map (fun (_, line, _, hit) -> line, hit))
                  [ "Bite", false; "Claw", true ]
                  "a miss does not lose the second, nor does moving in"

              let normal = roundOf (Some StoryDifficulty.Normal) [ bearId, [ 18; 3 ] ] [ strikes bearId bramId ] fight
              Expect.hasLength (attacks normal) 1 "one attack at Normal"
          }

          test "the second attack is not made at a hero the first felled, nor after a turn spent closing in" {
              let felled =
                  arena
                  |> withHp miraId 3
                  |> against [ bearId, Close ]
                  |> roundOf hard [ bearId, [ 18; 3 ]; miraId, [ 12 ] ] [ strikes bearId miraId ]

              Expect.hasLength (attacks felled) 1 "she is not struck as she lies there"
              Expect.equal (DeathSaves.ofCharacter (mira' felled.World)).Failures 0 "no failed save"

              let far = arena |> against [ bearId, Far ] |> roundOf hard [ bearId, [] ] [ strikes bearId bramId ]

              Expect.isEmpty (attacks far) "the turn went on the distance"
          } ]

[<Tests>]
let wounds =
    testList
        "wounds"
        [ test "Undead Fortitude: a save against 5 + the damage leaves the zombie at 1 HP" {
              // 15 HP; DC 5 + 15 = 20, Constitution +3.
              let held, standing = wound zombieId false 15 Slashing [ 17 ] arena
              Expect.equal standing.Hp.Current 1 "17 + 3 holds"
              Expect.equal standing.Life Alive ""

              match held with
              | [ Damaged(_, 15, _, reason, _) ] -> Expect.stringContains reason "should have felled it" "told"
              | other -> failtestf "%A" other

              Expect.equal (wound zombieId false 15 Slashing [ 16 ] arena |> snd).Life Dead "16 + 3 does not"
          }

          test "Undead Fortitude: no save, and no die, for a Critical Hit, Radiant damage or a lighter wound" {
              Expect.equal (wound zombieId true 15 Slashing [] arena |> snd).Life Dead "critical"
              Expect.equal (wound zombieId false 15 Radiant [] arena |> snd).Life Dead "radiant"
              Expect.equal (wound zombieId false 14 Slashing [] arena |> snd).Hp.Current 1 "still up without it"
              Expect.equal (wound wolfId false 20 Slashing [] arena |> snd).Life Dead "a wolf has none"
          }

          test "Vulnerability doubles and Immunity cancels" {
              Expect.equal (wound skeletonId false 4 Bludgeoning [] arena |> snd).Hp.Current 5 "13 less twice 4"
              Expect.equal (wound skeletonId false 4 Slashing [] arena |> snd).Hp.Current 9 "a blade"
              Expect.equal (wound skeletonId false 40 DamageType.Poison [] arena |> snd).Hp.Current 13 "no poison"
              Expect.equal (wound zombieId false 40 DamageType.Poison [] arena |> snd).Hp.Current 15 "nor here"
          } ]

[<Tests>]
let wholeFight =
    test "a whole fight with two wolves and a zombie, at fixed seeds: sound on every page, the same twice" {
        let foes = [ wolfId, Close; greyId, Near; zombieId, Near ]

        /// Both heroes strike the nearest foe each round, to the fight's end: the page events and the fight's end.
        let rec play difficulty seed page (current: World) last (told: Event list) =
            let orders: PlannedAction list =
                [ for id in [ miraId; bramId ] do
                      let target =
                          match current.Combat with
                          | Some fight -> CombatOrders.partyRetarget current fight
                          | None -> Some wolfId

                      match target with
                      | Some target when Sheet.canAct current.Characters[id] -> strikes id target
                      | _ -> () ]

            match Combat.playRoundWith difficulty seed page current foes last orders with
            | None -> failtest "a fight is on"
            | Some played ->
                let closing = Combat.close played.Outcome.World
                let after = Evolve.fold played.Outcome.World closing
                let told = told @ played.Outcome.Events @ closing
                Expect.equal (Invariants.check current after) [] $"seed {seed}, page {page}"

                match
                    closing
                    |> List.tryPick (function
                        | FightEnded how -> Some how
                        | _ -> None)
                with
                | Some how -> told, how
                | None when page > 60 -> failtest "the fight never ends"
                | None -> play difficulty seed (page + 1) after played.Orders told

        let fight difficulty seed = play difficulty seed 1 arena [] []
        Expect.equal (fight hard 7UL) (fight hard 7UL) "the same seed, the same fight"

        let all = [ for seed in 1UL .. 40UL -> fight hard seed |> fst ]
        let ever test = all |> List.exists (List.exists test)
        Expect.isTrue (ever (fun event -> event = ConditionAdded(bramId, Prone, None))) "someone is knocked down"

        Expect.isTrue
            (ever (function
                | Damaged(who, _, _, reason, hp) -> who = zombieId && hp.Current = 1 && reason.Contains "felled"
                | _ -> false))
            "the zombie gets up again"
    }
