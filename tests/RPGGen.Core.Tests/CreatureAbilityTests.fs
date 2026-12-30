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
                Fled = None
                Edges = None } ]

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

/// `id` after a blow of `amount`.
let private wound id amount kind (current: World) =
    (Evolve.fold current (Harm.damage current.Characters[id] amount kind "a blow")).Characters[id]

[<Tests>]
let blocks =
    test "the traits of the stat blocks on offer (SRD 5.2.1)" {
        let found =
            Srd.offeredBlocks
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
    }

/// `arena` with one more foe, by its key.
let private with' key =
    let built, _ = apply arena [ npc key (Some key) ]
    Evolve.fold built [ AttitudeChanged(CharacterId key, Hostile) ]

let private harms events =
    events
    |> List.choose (function
        | Damaged(who, amount, damageType, _, _) -> Some(who, amount, damageType)
        | _ -> None)

[<Tests>]
let addedDamage =
    let spiderId = CharacterId "giant-spider"

    let bite dice (current: World) =
        roundOf None [ spiderId, dice ] [ strikes spiderId bramId ] (current |> against [ spiderId, Close ])

    testList
        "a hit that adds damage of another type (#367)"
        [ test "a giant spider's bite pierces, then poisons, and the roll shows both" {
              let bitten = with' "giant-spider" |> withHp bramId 40 |> bite [ 15; 4; 3; 5 ]

              Expect.equal
                  (harms bitten.Events)
                  [ bramId, 7, Piercing; bramId, 8, DamageType.Poison ]
                  "1d8 + 3, then 2d6"

              let shown =
                  bitten.Rolls
                  |> List.pick (function
                      | Attacked(_, _, _, _, _, _, _, amount) -> Some amount
                      | _ -> None)

              Expect.equal shown 15 "7 and 8"
              Expect.equal bitten.World.Characters[bramId].Hp.Current 25 "40 less 15"
          }

          test "a Critical Hit doubles both sets of dice" {
              let bitten = with' "giant-spider" |> withHp bramId 60 |> bite [ 20; 1; 1; 1; 1; 1; 1 ]
              Expect.equal (harms bitten.Events) [ bramId, 5, Piercing; bramId, 4, DamageType.Poison ] "2d8 + 3, 4d6"
          }

          test "a wound that fells the target ends the hit: no failed death save from the same bite" {
              let bitten =
                  with' "giant-spider"
                  |> withHp bramId 5
                  |> against [ spiderId, Close ]
                  // Bram's own turn is a death save that succeeds.
                  |> roundOf None [ spiderId, [ 15; 4; 3; 5 ]; bramId, [ 12 ] ] [ strikes spiderId bramId ]

              let bram = bitten.World.Characters[bramId]
              Expect.equal (harms bitten.Events) [ bramId, 7, Piercing ] "the first wound only"
              Expect.equal bram.Life Down "down"
              Expect.equal (DeathSaves.ofCharacter bram).Failures 0 "no failure"
          }

          test "a wolf's bite is one wound, as before" {
              let bitten =
                  arena
                  |> withHp bramId 30
                  |> against [ wolfId, Close ]
                  |> roundOf None [ wolfId, [ 18; 3 ] ] [ strikes wolfId bramId ]

              Expect.equal (harms bitten.Events) [ bramId, 5, Piercing ] ""
          }

          test "the roll tells the harm done to one who resists it, not the dice (#582)" {
              let stone =
                  Evolve.fold (arena |> withHp bramId 30) [ ConditionAdded(bramId, Petrified, None) ]
                  |> against [ wolfId, Close ]
                  |> roundOf None [ wolfId, [ 18; 18; 3 ] ] [ strikes wolfId bramId ]

              let told =
                  stone.Rolls
                  |> List.tryPick (function
                      | Attacked(_, _, _, _, _, true, _, amount) -> Some amount
                      | _ -> None)

              Expect.equal (harms stone.Events) [ bramId, 2, Piercing ] "half of 5"
              Expect.equal told (Some 2) "as the page shows it"
          }

          test "Resistance halves, rounded down, and a wound of 1 is none" {
              let ghostId = CharacterId "ghost"
              let ghost = with' "ghost"
              Expect.equal (wound ghostId 9 Slashing ghost).Hp.Current 41 "45 less 4"
              Expect.equal (wound ghostId 1 Slashing ghost).Hp.Current 45 "none"
              Expect.equal (wound ghostId 9 Radiant ghost).Hp.Current 36 "no Resistance to Radiant damage"
          } ]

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
        "Pack Tactics and Multiattack: at Hard only"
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
        [ test "Undead Fortitude: at Hard a save against 5 + the damage leaves the zombie at 1 HP" {
              // 15 HP; DC 5 + 15 = 20, Constitution +3.
              let blow = Harm.damage arena.Characters[zombieId] 15 Slashing "a blow"

              match Harm.fortitude (Rng.fixedRolls [ 17 ]) arena [] blow with
              | [ Damaged(_, 15, _, reason, hp) ] ->
                  Expect.equal hp.Current 1 "17 + 3 holds"
                  Expect.stringContains reason "should have felled it" "told"
              | other -> failtestf "%A" other

              Expect.equal (Harm.fortitude (Rng.fixedRolls [ 16 ]) arena [] blow) blow "16 + 3 does not"

              let punched difficulty =
                  let outcome =
                      arena
                      |> withHp zombieId 1
                      |> against [ zombieId, Close ]
                      |> roundOf difficulty [ bramId, [ 15; 20 ]; zombieId, [ 2 ] ] [ strikes bramId zombieId ]

                  outcome.World.Characters[zombieId].Life

              Expect.equal (punched hard) Alive "in a fight"
              Expect.equal (punched (Some StoryDifficulty.Normal)) Dead "not at Normal"
              Expect.equal (punched None) Dead "nor with no difficulty"
          }

          test "Undead Fortitude: no save, and no die, for a Critical Hit, Radiant damage or a creature without it" {
              let unsaved id rolls kind =
                  let blow = Harm.damage arena.Characters[id] 20 kind "a blow"
                  Expect.equal (Harm.fortitude (Rng.fixedRolls []) arena rolls blow) blow $"{id} {kind}"

              let d20 =
                  { Faces = [ 20 ]
                    Kept = 20
                    Modifier = 0
                    Total = 20
                    Advantage = Normal }

              unsaved zombieId [ Attacked(bramId, zombieId, "Longsword", d20, 8, true, true, 20) ] Slashing
              unsaved zombieId [] Radiant
              unsaved wolfId [] Slashing
          }

          test "Vulnerability doubles and Immunity cancels" {
              Expect.equal (wound skeletonId 4 Bludgeoning arena).Hp.Current 5 "13 less twice 4"
              Expect.equal (wound skeletonId 4 Slashing arena).Hp.Current 9 "a blade"
              Expect.equal (wound skeletonId 40 DamageType.Poison arena).Hp.Current 13 "no poison"
              Expect.equal (wound zombieId 40 DamageType.Poison arena).Hp.Current 15 "nor here"
          } ]

[<Tests>]
let newcomers =
    test "whole fights with creatures that wait: sound on every page" {
        for key in Srd.statBlocks |> List.map _.Key |> List.except Srd.statBlockKeys do
            let id = CharacterId key
            let start = with' key |> withHp miraId 60 |> withHp bramId 60

            let rec play page (current: World) last =
                let orders =
                    [ for hero in [ miraId; bramId ] do
                          if Sheet.canAct current.Characters[hero] then
                              strikes hero id ]

                match Combat.playRoundWith hard 11UL page current [ id, Close ] last orders with
                | None -> failtest $"{key}: a fight is on"
                | Some played ->
                    let closing = Combat.close played.Outcome.World
                    let after = Evolve.fold played.Outcome.World closing
                    Expect.equal (Invariants.check current after) [] $"{key}, page {page}"

                    if closing |> List.exists _.IsFightEnded |> not && page < 80 then
                        play (page + 1) after played.Orders

            play 1 start []
    }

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
