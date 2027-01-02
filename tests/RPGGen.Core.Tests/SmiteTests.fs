/// Spells that land with a weapon's hit (#405, docs/design/smites.md): the smites, Ensnaring Strike and True Strike;
/// and Flame Blade, whose attacks go on while it is held.
module RPGGen.Core.Tests.SmiteTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private id = CharacterId
let private pell = id "pell"
let private rhea = id "rhea"
let private wren = id "wren"
let private ogre = id "ogre"
let private wight = id "wight"
let private wolfId = id "wolf"

let private weapon name key equip : Setup.GearSpec =
    { Name = name
      Kind = Weapon key
      Equip = equip
      Count = 1 }

let private pc name classKey (str, dex, con, int, wis, cha) skills gear : Setup.PcSpec =
    { Name = name
      Pronouns = None
      Concept = classKey
      Visual = classKey
      Description = classKey
      Class = classKey
      Abilities =
        { Str = str
          Dex = dex
          Con = con
          Int = int
          Wis = wis
          Cha = cha }
      Skills = skills
      Expertise = []
      Gear = gear
      GoldGp = 5 }

let private atLevel level (current: World) =
    current.Party
    |> List.fold
        (fun (soFar: World) who ->
            let character = soFar.Characters[who]

            Evolve.fold
                soFar
                (LevelGained(who, level, character.Hp) :: ClassFeatures.levelUp character level
                 @ Spellcasting.levelUp character level))
        current

let private knowing who spells (current: World) =
    let known = current.Characters[who].Spells |> Option.defaultValue Set.empty
    Evolve.evolve current (SpellsSet(who, Set.union known (Set.ofList spells)))

/// Pell the paladin (longsword +5, 1d10+3; a sling), Rhea the ranger (longbow and shortsword) and Wren the wizard
/// (Int 16, a dagger), all of level 3, with a Hostile ogre, wight and wolf.
let private party =
    let members =
        [ pc
              "Pell"
              "paladin"
              (16, 10, 14, 8, 12, 14)
              [ Athletics; Insight ]
              [ weapon "Longsword" "longsword" true; weapon "Sling" "sling" false ]
          pc
              "Rhea"
              "ranger"
              (10, 16, 14, 8, 14, 10)
              [ Athletics; Perception; Survival ]
              [ weapon "Longbow" "longbow" true; weapon "Shortsword" "shortsword" false ]
          pc "Wren" "wizard" (8, 12, 14, 16, 12, 10) [ Arcana; History ] [ weapon "Dagger" "dagger" true ] ]

    let events = Expect.wantOk (Setup.opening { opening with Party = members }) "a valid party"

    let built, _ =
        apply
            (Evolve.fold Evolve.empty events)
            [ npc "Ogre" (Some "ogre"); npc "Wight" (Some "wight"); npc "Wolf" (Some "wolf") ]

    [ ogre; wight; wolfId ]
    |> List.map (fun foe -> AttitudeChanged(foe, Hostile))
    |> Evolve.fold built
    |> atLevel 3
    |> knowing pell [ "searing-smite"; "shining-smite" ]
    |> knowing rhea [ "ensnaring-strike" ]
    |> knowing wren [ "true-strike"; "flame-blade" ]
    |> fun current ->
        Evolve.evolve
            current
            (ResourceGranted(
                pell,
                Spellcasting.slotPool 2,
                { Current = 1
                  Max = 1
                  Recharge = OnLongRest }
            ))

let private uses who pool (current: World) =
    current.Characters[who].Resources.TryFind pool |> Option.map _.Current |> Option.defaultValue 0

let private slots who level current = uses who (Spellcasting.slotPool level) current
let private spend who pool (current: World) = Evolve.evolve current (ResourceSet(who, pool, 0))

/// Pell's free Divine Smite is gone, so a slot pays.
let private plain = party |> spend pell Features.Pools.paladinsSmite

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private cast actor intent spell targets = act actor intent (Cast(SpellId spell, targets))

let private play rolls (current: World) action = Mechanics.run (Rng.fixedRolls rolls) current [ action ]

let private wounds (events: Event list) =
    events
    |> List.choose (function
        | Damaged(who, amount, damageType, _, _) -> Some(who, amount, damageType)
        | _ -> None)

let private refusal (rolls: RollResult list) =
    rolls
    |> List.tryPick (function
        | Refused(_, reason) -> Some reason
        | _ -> None)

let private refused (outcome: Mechanics.Outcome) (fragment: string) =
    Expect.stringContains (refusal outcome.Rolls |> Option.defaultValue "not refused") fragment "the reason"
    Expect.isEmpty outcome.Events "nothing happened"

let private hitOf (rolls: RollResult list) =
    rolls
    |> List.pick (function
        | Attacked(_, target, name, _, _, hit, critical, damage) -> Some(target, name, hit, critical, damage)
        | _ -> None)

[<Tests>]
let smites =
    testList
        "smites"
        [ test "the SRD's figures" {
              let of' key = (Spells.tryFind key |> Option.get).Effect, (Spells.tryFind key |> Option.get).Scaling

              let extra key =
                  match of' key with
                  | Spells.OnHit hit, scaling ->
                      hit.Extra |> Option.map (fun damage -> Dice.format damage.Dice, damage.Type), scaling
                  | other -> failtestf "%s: %A" key other

              let more count sides = Spells.ExtraDice(Dice.d count sides)
              Expect.equal (extra "divine-smite") (Some("2d8", Radiant), more 1 8) "Divine Smite"
              Expect.equal (extra "searing-smite") (Some("1d6", Fire), more 1 6) "Searing Smite"
              Expect.equal (extra "shining-smite") (Some("2d6", Radiant), more 1 6) "Shining Smite"
              Expect.equal (extra "ensnaring-strike") (None, Spells.NoScaling) "Ensnaring Strike"
              Expect.equal (extra "true-strike") (Some("0d6", Radiant), more 1 6) "True Strike"

              match of' "flame-blade" with
              | Spells.SpellAttack attack, scaling ->
                  Expect.equal (Dice.format attack.Damage.Dice, attack.Damage.Type) ("3d6", Fire) "Flame Blade"
                  Expect.isTrue (attack.Damage.AddModifier && attack.Melee) "melee, plus the modifier"
                  Expect.equal scaling (more 1 6) "a die for a slot level"
              | other -> failtestf "%A" other
          }

          test "a hit spends the slot and adds the dice" {
              let outcome = play [ 15; 6; 4; 5 ] plain (cast pell "Pell smites the ogre" "divine-smite" [ ogre ])

              Expect.equal
                  (hitOf outcome.Rolls)
                  (ogre, "Longsword and Divine Smite", true, false, 18)
                  "told in one line"

              Expect.equal (wounds outcome.Events) [ ogre, 9, Slashing; ogre, 9, Radiant ] "the blow, then 2d8"
              Expect.equal (slots pell 1 outcome.World) (slots pell 1 plain - 1) "one slot"
              Expect.isTrue (outcome.Attacked.Contains ogre) "attacked on this page"

              let dice =
                  outcome.Events
                  |> List.choose (function
                      | DamageRolled(source, dice) ->
                          Some(source, dice |> List.sumBy (fun group -> List.sum group.Faces + group.Modifier))
                      | _ -> None)

              Expect.equal
                  dice
                  [ OfAttack(pell, ogre), 9; OfSpellOnHit(pell, ogre), 9 ]
                  "the blow's dice and the spell's make up the 18 that the roll tells"
          }

          test "a miss spends nothing" {
              let outcome = play [ 2 ] plain (cast pell "Pell smites the ogre" "divine-smite" [ ogre ])

              Expect.equal
                  (hitOf outcome.Rolls)
                  (ogre, "Longsword (Divine Smite not spent)", false, false, 0)
                  "a miss, told plainly"

              Expect.isEmpty outcome.Events "no slot, no wound"
          }

          test "a blow that fells the foe by itself keeps the slot" {
              let weak = Evolve.fold plain (Harm.damage plain.Characters[wolfId] 9 Piercing "a test")

              let outcome = play [ 15; 6 ] weak (cast pell "Pell smites the wolf" "divine-smite" [ wolfId ])

              Expect.equal outcome.World.Characters[wolfId].Life Dead "felled"

              Expect.equal
                  (hitOf outcome.Rolls)
                  (wolfId, "Longsword (Divine Smite not spent)", true, false, 9)
                  "by the sword"

              Expect.equal (slots pell 1 outcome.World) (slots pell 1 plain) "the slot is kept"
          }

          test "Paladin's Smite pays first" {
              let outcome = play [ 15; 6; 4; 5 ] party (cast pell "Pell smites the ogre" "divine-smite" [ ogre ])

              Expect.equal (uses pell Features.Pools.paladinsSmite outcome.World) 0 "the free one"
              Expect.equal (slots pell 1 outcome.World) (slots pell 1 party) "no slot"
          }

          test "a Critical Hit doubles the smite's dice" {
              let outcome =
                  play [ 20; 6; 6; 1; 2; 3; 4 ] plain (cast pell "Pell smites the ogre" "divine-smite" [ ogre ])

              Expect.equal (wounds outcome.Events) [ ogre, 15, Slashing; ogre, 10, Radiant ] "2d10+3 and 4d8"
          }

          test "Resistance halves the smite's own damage" {
              let petrified =
                  play
                      [ 15; 6; 5; 5 ]
                      (Evolve.evolve plain (ConditionAdded(ogre, Petrified, None)))
                      (cast pell "Pell's searing smite" "searing-smite" [ ogre ])

              Expect.equal (wounds petrified.Events |> List.last) (ogre, 2, Fire) "half of 5"
          }

          test "a higher slot and an Undead foe each add a d8" {
              let last = plain |> spend pell (Spellcasting.slotPool 1)

              let outcome =
                  play [ 15; 6; 1; 2; 3; 4 ] last (cast pell "Pell smites the wight" "divine-smite" [ wight ])

              Expect.equal (wounds outcome.Events |> List.last) (wight, 10, Radiant) "2d8 + 1d8 + 1d8"
              Expect.equal (slots pell 2 outcome.World) 0 "the level 2 slot"
          }

          test "with no slot left it is refused before the swing" {
              let spent = plain |> spend pell (Spellcasting.slotPool 1) |> spend pell (Spellcasting.slotPool 2)
              refused (play [ 15 ] spent (cast pell "Pell smites the ogre" "divine-smite" [ ogre ])) "slot left"
          }

          test "one who does not know the spell is refused, and so are no target, a friend and a bow" {
              refused (play [ 15 ] party (cast rhea "Rhea smites the ogre" "divine-smite" [ ogre ])) "does not know"
              refused (play [ 15 ] plain (cast pell "Pell smites" "divine-smite" [])) "needs a foe to strike"
              refused (play [ 15 ] plain (cast pell "Pell smites Rhea" "divine-smite" [ rhea ])) "a companion"

              refused
                  (play [ 15 ] plain (cast pell "Pell smites the ogre with a sling stone" "divine-smite" [ ogre ]))
                  "melee weapon"
          }

          test "bare hands smite" {
              let unarmed =
                  { plain with
                      Items = plain.Items |> Map.filter (fun _ item -> item.Holder <> HeldBy pell) }

              let outcome = play [ 15; 4; 5 ] unarmed (cast pell "Pell smites the ogre" "divine-smite" [ ogre ])

              let _, name, _, _, _ = hitOf outcome.Rolls
              Expect.equal name "Unarmed Strike and Divine Smite" "a fist"
          }

          test "Searing Smite burns with the hit; Shining Smite holds Concentration" {
              let searing = play [ 15; 6; 4 ] plain (cast pell "Pell's searing smite" "searing-smite" [ ogre ])

              Expect.equal (wounds searing.Events |> List.last) (ogre, 4, Fire) "1d6 Fire"

              let shining = play [ 15; 6; 4; 5 ] plain (cast pell "Pell's shining smite" "shining-smite" [ ogre ])

              Expect.equal (wounds shining.Events |> List.last) (ogre, 9, Radiant) "2d6 Radiant"

              Expect.equal
                  (shining.World.Characters[pell].Concentration |> Option.map _.Spell)
                  (Some "shining-smite")
                  "held"

              let missed = play [ 2 ] shining.World (cast pell "Pell's shining smite" "shining-smite" [ ogre ])

              Expect.isEmpty missed.Events "refused or missed, the first one still holds"
          } ]

[<Tests>]
let strikes =
    testList
        "strikes with a weapon"
        [ test "Ensnaring Strike holds one who fails the save, while the ranger concentrates" {
              let outcome = play [ 15; 4; 2 ] party (cast rhea "Rhea shoots the wolf" "ensnaring-strike" [ wolfId ])

              Expect.equal
                  (hitOf outcome.Rolls)
                  (wolfId, "Longbow and Ensnaring Strike", true, false, 7)
                  "no more damage"

              Expect.isTrue (outcome.World.Characters[wolfId].Conditions.ContainsKey Restrained) "held"
              Expect.isEmpty (Invariants.check party outcome.World) "invariants"

              let over =
                  Spellcasting.endConcentration outcome.World outcome.World.Characters[rhea] "a test"
                  |> Evolve.fold outcome.World

              Expect.isFalse (over.Characters[wolfId].Conditions.ContainsKey Restrained) "free when it ends"
          }

          test "a made save ends Ensnaring Strike, and the slot is spent" {
              let outcome = play [ 15; 4; 19 ] party (cast rhea "Rhea shoots the wolf" "ensnaring-strike" [ wolfId ])

              Expect.isNone outcome.World.Characters[rhea].Concentration "nothing to hold"
              Expect.isEmpty outcome.World.Characters[wolfId].Conditions "free"
              Expect.equal (slots rhea 1 outcome.World) (slots rhea 1 party - 1) "one slot"
          }

          test "a Large creature has Advantage on the save" {
              let saves target =
                  (play [ 15; 4; 2; 3 ] party (cast rhea "Rhea shoots" "ensnaring-strike" [ target ])).Rolls
                  |> List.pick (function
                      | Checked(_, _, _, roll, _) -> Some roll.Advantage
                      | _ -> None)

              Expect.equal (saves ogre) Advantage "an ogre is Large"
              Expect.equal (saves wolfId) Normal "a wolf is not"
          }

          test "Ensnaring Strike needs a weapon" {
              let unarmed =
                  { party with
                      Items = party.Items |> Map.filter (fun _ item -> item.Holder <> HeldBy rhea) }

              refused (play [ 15 ] unarmed (cast rhea "Rhea strikes" "ensnaring-strike" [ ogre ])) "needs a weapon"
          }

          test "True Strike uses the casting ability, and adds Radiant dice from level 5" {
              let swing rolls current =
                  play rolls current (cast wren "Wren strikes the ogre true" "true-strike" [ ogre ])

              let low = swing [ 15; 2 ] party

              match low.Rolls with
              | [ Attacked(_, _, "Dagger and True Strike", roll, _, true, _, 5) ] ->
                  Expect.equal roll.Modifier 5 "Intelligence 3 + proficiency 2"
              | other -> failtestf "%A" other

              Expect.equal (wounds low.Events) [ ogre, 5, Piercing ] "1d4 + 3"

              let _, missed, _, _, _ = hitOf (swing [ 2 ] party).Rolls
              Expect.equal missed "Dagger" "a cantrip has no slot to keep"
              let high = swing [ 15; 2; 6 ] (atLevel 5 party)
              Expect.equal (wounds high.Events |> List.last) (ogre, 6, Radiant) "1d6 more"
          }

          test "Flame Blade strikes when cast, and again with no slot while it is held" {
              let burn current =
                  play [ 15; 1; 2; 3 ] current (cast wren "Wren swings the flame blade" "flame-blade" [ ogre ])

              let first = burn party
              Expect.equal (wounds first.Events) [ ogre, 9, Fire ] "3d6 + 3"
              Expect.equal (slots wren 2 first.World) (slots wren 2 party - 1) "a level 2 slot"

              let again = burn (first.World |> spend wren (Spellcasting.slotPool 2))
              Expect.equal (wounds again.Events) [ ogre, 9, Fire ] "it burns on"

              Expect.equal
                  again.World.Characters[wren].Concentration
                  first.World.Characters[wren].Concentration
                  "the same"

              let dropped =
                  Spellcasting.endConcentration first.World first.World.Characters[wren] "a test"
                  |> Evolve.fold first.World
                  |> spend wren (Spellcasting.slotPool 2)

              refused (burn dropped) "slot left"
          } ]

let private combatant who side zone initiative =
    { Id = who
      Side = side
      Initiative = initiative
      Zone = zone }

let private fighting zone (current: World) =
    Evolve.evolve
        current
        (FightBegan
            { Round = 1
              Order =
                [ combatant pell PartySide None 20
                  combatant rhea PartySide None 15
                  combatant wolfId FoeSide (Some zone) 5
                  combatant ogre FoeSide (Some zone) 4 ]
              Timers = []
              StartedOnPage = 3
              Fled = None
              Edges = None })

let private round (rolls: Map<CharacterId, int list>) current orders =
    Round.round (fun who -> Rng.fixedRolls (rolls.TryFind who |> Option.defaultValue [ 1 ])) Set.empty current orders

[<Tests>]
let fights =
    testList
        "smites in a round"
        [ test "the smite moves in from Near, and lands" {
              let outcome =
                  round
                      (Map [ pell, [ 15; 6; 4; 5 ] ])
                      (fighting Near plain)
                      [ cast pell "Pell smites the ogre" "divine-smite" [ ogre ] ]

              Expect.equal (hitOf outcome.Rolls) (ogre, "Longsword and Divine Smite", true, false, 18) "hit"
              Expect.contains outcome.Events (ZoneChanged(ogre, Close)) "moved in"
              Expect.equal (slots pell 1 outcome.World) (slots pell 1 plain - 1) "one slot"
          }

          test "a smite takes the edges of a clever act as any blow does, and uses up the hero's own once (#398)" {
              let won on kind =
                  EdgeWon
                      { On = on
                        Kind = kind
                        By = rhea
                        EndsAfterRound = 4 }

              let smite = cast pell "Pell smites the ogre" "divine-smite" [ ogre ]

              let diceOf edges =
                  let current = edges |> Evolve.fold (fighting Close plain)
                  let outcome = round (Map [ pell, [ 15; 12; 4; 5; 6; 3 ] ]) current [ smite ]

                  let d20 =
                      outcome.Rolls
                      |> List.pick (function
                          | Attacked(who, _, _, d20, _, _, _, _) when who = pell -> Some d20
                          | _ -> None)

                  d20.Advantage, outcome.Events |> List.filter _.IsEdgeEnded

              Expect.equal (diceOf [ won ogre EdgeKind.Open ]) (Advantage, []) "an open foe"

              Expect.equal
                  (diceOf [ won pell EdgeKind.Hidden ])
                  (Advantage, [ EdgeEnded(pell, EdgeKind.Hidden) ])
                  "out of hiding, once"
          }

          test "the foe's save after Ensnaring Strike wins no edge (#398)" {
              let vines = cast rhea "Rhea's vines" "ensnaring-strike" [ wolfId ]
              let answers = Map [ (rhea, vines.Intent), EdgeAnswer(wolfId, Opening) ]

              for save in [ 2; 20 ] do
                  let streams who = Rng.fixedRolls (if who = rhea then [ 15; 4; save ] else [ 1 ])

                  let outcome = Round.roundAnswered answers None streams Set.empty (fighting Close party) [ vines ]

                  Expect.exists outcome.Rolls _.IsChecked "the wolf's save is rolled"
                  Expect.isFalse (outcome.Events |> List.exists _.IsEdgeWon) "and is no act of hers"
          }

          test "a hidden caster has Advantage on the first ray alone, and a spell with a save ends the hiding (#398)" {
              let withWren (current: World) =
                  { current with
                      Combat =
                          current.Combat
                          |> Option.map (fun combat ->
                              { combat with
                                  Order = combatant wren PartySide None 10 :: combat.Order }) }

              let hidden =
                  Evolve.evolve
                      (fighting Near party |> withWren |> knowing wren [ "scorching-ray"; "burning-hands" ])
                      (EdgeWon
                          { On = wren
                            Kind = EdgeKind.Hidden
                            By = wren
                            EndsAfterRound = 2 })

              let endings (outcome: RoundOutcome) =
                  outcome.Events |> List.filter ((=) (EdgeEnded(wren, EdgeKind.Hidden))) |> List.length

              let rays =
                  round (Map [ wren, [ 2; 3; 2; 2; 2; 2 ] ]) hidden [ cast wren "Wren casts" "scorching-ray" [ ogre ] ]

              Expect.equal
                  (rays.Rolls
                   |> List.choose (function
                       | Attacked(who, _, _, roll, _, _, _, _) when who = wren -> Some roll.Advantage
                       | _ -> None))
                  [ Advantage; Normal; Normal ]
                  "one blow from hiding"

              Expect.equal (endings rays) 1 "it ends once"

              let hands =
                  round
                      (Map [ wren, [ 1; 1; 1 ]; ogre, [ 10; 10; 10; 10 ] ])
                      hidden
                      [ cast wren "Wren casts" "burning-hands" [ ogre ] ]

              Expect.equal (endings hands) 1 "a spell is spoken"
          }

          test "a weapon thrown last round is in hand again, and the blow with the spell is made with it (#535)" {
              let owned who name (current: World) =
                  World.itemsHeldBy who current |> List.find (fun item -> item.Name = name) |> _.Id

              let struck who (rolls: RollResult list) =
                  rolls
                  |> List.tryPick (function
                      | Attacked(attacker, _, weapon, _, _, _, _, _) when attacker = who -> Some weapon
                      | _ -> None)

              for who, name, words, spell in
                  [ pell, "Longsword", "Pell smites the ogre with a heavy blow from his longsword", "divine-smite"
                    pell, "Longsword", "Pell smites the ogre", "divine-smite"
                    wren, "Dagger", "Wren strikes the ogre truly", "true-strike" ] do
                  let fight = fighting Close party

                  // Wren stands in the fight for Rhea.
                  let start =
                      { fight with
                          Combat =
                              fight.Combat
                              |> Option.map (fun combat ->
                                  { combat with
                                      Order =
                                          combat.Order
                                          |> List.map (fun one ->
                                              if one.Id = rhea then { one with Id = wren } else one) }) }

                  let item = owned who name start

                  let thrown =
                      (round
                          (Map [ who, [ 2; 2 ] ])
                          start
                          [ act who $"hurls the {name} at the ogre" (Attack(ogre, Some item)) ])
                          .World

                  Expect.isTrue (thrown.Lying.ContainsKey item) $"{name} lies there"
                  // As a round page begins.
                  let thrown = Evolve.fold thrown (Throws.returned thrown)

                  let orders =
                      if spell = "divine-smite" then
                          CastChoice.smites thrown words [ act who words (Attack(ogre, Some item)) ]
                      else
                          [ cast who words spell [ ogre ] ]

                  Expect.isTrue orders.Head.Kind.IsCast $"a cast: {words}"
                  let next = round (Map [ who, [ 15; 4; 4; 4; 4 ] ]) thrown orders
                  let told = struck who next.Rolls |> Option.defaultValue "nothing"
                  Expect.stringStarts told name words
                  Expect.equal next.World.Items[item].Holder (HeldBy who) $"in hand: {words}"
          }

          test "one who smites and then leaves can be struck as they go (#397)" {
              let withCave, _ =
                  apply
                      plain
                      [ CreateLocation
                            { Name = "Ledge Cave"
                              Description = "a dry cave"
                              Visual = "dark cave mouth"
                              ConnectTo = Some(Place "here")
                              WayThere = "up the slick rock"
                              WayBack = "down to the beach"
                              PartyEntersNow = false } ]

              let current = fighting Close withCave
              let toward = (Commands.exits current).Head.To

              let orders =
                  [ cast pell "Pell smites the ogre" "divine-smite" [ ogre ]
                    act pell "leaves" (Flee toward)
                    act rhea "leaves" (Flee toward) ]

              let outcome = round (Map [ pell, [ 15; 6; 4; 5 ] ]) current orders
              Expect.exists outcome.Events _.IsPartyMoved "they got away"

              Expect.equal
                  (hitOf outcome.Rolls)
                  (ogre, "Longsword and Divine Smite", true, false, 18)
                  "the smite landed"

              let struck =
                  outcome.Rolls
                  |> List.skip (outcome.Turns |> List.sumBy (snd >> List.length))
                  |> List.choose (function
                      | Attacked(_, target, _, _, _, _, _, _) -> Some target
                      | _ -> None)

              Expect.isNonEmpty struck "a parting hit"
              Expect.all struck ((=) pell) "at Pell alone"
          }

          test "from Far the turn goes on closing in, and the slot is kept" {
              let outcome =
                  round
                      (Map [ pell, [ 15; 6; 4; 5 ] ])
                      (fighting Far plain)
                      [ cast pell "Pell smites the ogre" "divine-smite" [ ogre ] ]

              Expect.isTrue (outcome.Rolls |> List.contains (Closed(pell, ogre, Near))) "closing"
              Expect.equal (slots pell 1 outcome.World) (slots pell 1 plain) "kept"
          }

          test "a foe that fell earlier in the round gives another one" {
              let start = fighting Close plain
              let weak = Evolve.fold start (Harm.damage start.Characters[wolfId] 9 Piercing "a test")

              let outcome =
                  round
                      (Map [ pell, [ 15; 6; 4; 5 ]; rhea, [ 15; 15; 4; 2; 2 ] ])
                      weak
                      [ act pell "Pell cuts the wolf" (Attack(wolfId, None))
                        cast rhea "Rhea's vines" "ensnaring-strike" [ wolfId ] ]

              Expect.isTrue (outcome.Fallbacks |> List.contains rhea) "aimed anew"
              Expect.isTrue (outcome.World.Characters[ogre].Conditions.ContainsKey Restrained) "the ogre is held"

              let name =
                  outcome.Rolls
                  |> List.pick (function
                      | Attacked(who, _, name, _, _, _, _, _) when who = rhea -> Some name
                      | _ -> None)

              Expect.equal name "Shortsword and Ensnaring Strike" "a blade for a foe that stands close"
          }

          test "Ensnaring Strike's hold ends after the target's next turn" {
              let isHeld (current: World) = current.Characters[wolfId].Conditions.ContainsKey Restrained

              let shoot (start: World) =
                  (round
                      (Map [ rhea, [ 15; 4; 2 ] ])
                      start
                      [ cast rhea "Rhea's vines hold the wolf" "ensnaring-strike" [ wolfId ] ])
                      .World

              let nextRound current = Evolve.fold current (Round.endRound current)

              let held = shoot (fighting Close party)
              Expect.isTrue (isHeld held) "through the wolf's turn, later in the round"
              Expect.isFalse (isHeld (nextRound held)) "free at the round's end"
              Expect.isNone (nextRound held).Characters[rhea].Concentration "and the spell is over"

              let start = fighting Close party

              let wolfFirst =
                  { start with
                      Combat =
                          start.Combat
                          |> Option.map (fun combat ->
                              { combat with
                                  Order =
                                      combatant wolfId FoeSide (Some Close) 25
                                      :: (combat.Order |> List.filter (fun other -> other.Id <> wolfId)) }) }

              let held = shoot wolfFirst |> nextRound
              Expect.isTrue (isHeld held) "its turn was over: the hold covers the next"
              Expect.isFalse (isHeld (nextRound held)) "then it is free"
          }

          test "a hero whose Bonus Action a feature took makes a plain blow" {
              let play orders = round (Map [ pell, [ 15; 6; 4; 5 ] ]) (fighting Close plain) orders

              let sense = act pell "Pell opens his divine sense" (UseFeature(FeatureId "divine-sense", None))

              let outcome =
                  play [ sense; cast pell "Pell smites the ogre with his longsword" "divine-smite" [ ogre ] ]

              Expect.equal (hitOf outcome.Rolls) (ogre, "Longsword", true, false, 9) "the sword alone"
              Expect.equal (slots pell 1 outcome.World) (slots pell 1 plain) "no slot"

              Expect.equal
                  (refusal outcome.Rolls)
                  (Some "no Divine Smite is cast: one bonus action per round")
                  "told plainly"

              let truly =
                  round
                      (Map [ wren, [ 15; 2 ] ])
                      (Evolve.evolve (fighting Close plain) (CombatantJoined(combatant wren PartySide None 18)))
                      [ cast wren "Wren strikes the ogre true" "true-strike" [ ogre ] ]

              let _, name, _, _, _ = hitOf truly.Rolls
              Expect.equal name "Dagger and True Strike" "an action, not a Bonus Action"
          }

          test "a feature that cannot be used takes no Bonus Action from a smite (#582)" {
              // Rhea is not hurt, so there is nothing for the hands to mend.
              let lay = act pell "Pell lays his hands on Rhea" (UseFeature(FeatureId "lay-on-hands", Some rhea))

              let outcome =
                  round
                      (Map [ pell, [ 15; 6; 4; 5 ] ])
                      (fighting Close plain)
                      [ lay; cast pell "Pell smites the ogre with his longsword" "divine-smite" [ ogre ] ]

              let _, name, _, _, _ = hitOf outcome.Rolls
              Expect.stringContains name "Divine Smite" "the smite lands"
              Expect.equal (slots pell 1 outcome.World) (slots pell 1 plain - 1) "and is paid for"
              Expect.equal (refusal outcome.Rolls) (Some "no Lay on Hands is used: Rhea is not hurt") "the hands alone"
          }

          test "with no new order the smite's blow is repeated, and spends no slot (#423)" {
              let start = fighting Close plain
              let combat = start.Combat |> Option.get
              let sword = World.itemsHeldBy pell plain |> List.find (fun item -> item.Name = "Longsword") |> _.Id

              let repeated current order =
                  CombatOrders.withDefaults current combat [ order ] []
                  |> fst
                  |> List.find (fun next -> next.Actor = order.Actor)

              let smite = cast pell "Pell smites the ogre with the Longsword" "divine-smite" [ ogre ]

              Expect.equal
                  (repeated start smite)
                  (act pell "Pell keeps attacking Ogre" (Attack(ogre, Some sword)))
                  "a plain blow with the same sword"

              let shot = cast rhea "Rhea shoots the ogre" "ensnaring-strike" [ ogre ]
              Expect.isTrue (repeated start shot).Kind.IsAttack "Ensnaring Strike too"

              let truly = cast rhea "Rhea strikes true" "true-strike" [ ogre ]
              Expect.equal (repeated start truly).Kind truly.Kind "True Strike costs nothing: the same again"

              // A cast names no weapon, and the words of the first one are gone (#479).
              for weapon in [ "Longbow"; "Shortsword" ] do
                  let named = cast rhea $"Rhea strikes true with the {weapon}" "true-strike" [ ogre ]
                  Expect.stringContains (repeated start named).Intent weapon "with the same weapon"

              Expect.equal (repeated start truly).Intent "Rhea keeps attacking Ogre" "none was named: code picks again"

              let dead = Evolve.fold start [ LifeChanged(ogre, Dead) ]
              Expect.isTrue (repeated dead smite).Kind.IsDodge "no blow at the dead"
          }

          test "with no new order a free attack cantrip is cast again; a slot or an area is not (#423)" {
              let start =
                  fighting Close plain
                  |> knowing rhea [ "fire-bolt"; "sacred-flame"; "acid-splash"; "guiding-bolt"; "light" ]

              let combat = start.Combat |> Option.get

              let repeated current spell targets =
                  CombatOrders.withDefaults current combat [ cast rhea $"Rhea casts {spell}" spell targets ] []
                  |> fst
                  |> List.find (fun next -> next.Actor = rhea)
                  |> _.Kind

              for spell in [ "fire-bolt"; "sacred-flame" ] do
                  Expect.equal
                      (repeated start spell [ ogre ])
                      (cast rhea "" spell [ ogre ]).Kind
                      $"{spell} at the same foe again"

              for spell, targets, why in
                  [ "guiding-bolt", [ ogre ], "it costs a slot"
                    "acid-splash", [ ogre ], "its area could catch a friend"
                    "light", [ ogre ], "it harms nobody"
                    "poison-spray", [ ogre ], "Rhea does not know it"
                    "fire-bolt", [ pell ], "Pell is no foe" ] do
                  Expect.isTrue (repeated start spell targets).IsDodge $"{spell}: {why}"

              let dead = Evolve.fold start [ LifeChanged(ogre, Dead) ]
              Expect.isTrue (repeated dead "fire-bolt" [ ogre ]).IsDodge "nothing at the dead"
          }

          test "a foe counts a smite as a blow from the one who made it (#423)" {
              let start = fighting Close plain
              let combat = start.Combat |> Option.get

              // Equal claims but for the blow: the one who struck the ogre draws it.
              let drawn who =
                  CombatOrders.spreadTarget start combat [ cast who "the ogre" "divine-smite" [ ogre ] ] Map.empty ogre

              Expect.equal (drawn pell, drawn rhea) (Some pell, Some rhea) "the nearest threat"
          }

          test "a smite starts the fight Close, a shot with Ensnaring Strike starts it Near" {
              let start actor spell = Combat.partyAttacks 7UL 4 plain [ cast actor "the ogre" spell [ ogre ] ]

              Expect.equal (start pell "divine-smite") [ ogre, Close ] "struck"
              Expect.equal (start rhea "ensnaring-strike") [ ogre, Near ] "shot at"
          } ]

[<Tests>]
let words =
    let sword = World.itemsHeldBy pell plain |> List.find (fun item -> item.Name = "Longsword") |> _.Id

    let settle input actions = CastChoice.smites plain input actions
    let attack intent = act pell intent (Attack(ogre, Some sword))
    let kinds actions = actions |> List.map (fun (action: PlannedAction) -> action.Kind)
    let smite key = Cast(SpellId key, [ ogre ])

    testList
        "the words of a smite"
        [ test "an attack whose words say smite is the smite the hero knows" {
              Expect.equal
                  (settle "I smite the ogre!" [ attack "Pell strikes the ogre" ])
                  [ { attack "Pell strikes the ogre with the Longsword" with
                        Kind = smite "divine-smite" } ]
                  "the player's word"

              Expect.equal
                  (settle "Pell uses his searing smite on the ogre" [ attack "Pell smites the ogre" ] |> kinds)
                  [ smite "searing-smite" ]
                  "the one it names"
          }

          test "a cast with no foe takes the foe of the hero's attack" {
              for targets in [ []; [ pell ] ] do
                  Expect.equal
                      (settle
                          "Pell attacks the ogre and casts divine smite"
                          [ attack "Pell attacks the ogre"; cast pell "Pell casts divine smite" "divine-smite" targets ]
                       |> kinds)
                      [ smite "divine-smite" ]
                      "one swing at the ogre"
          }

          test "the model's word alone spends no slot" {
              let struck = [ attack "Pell smites the ogre" ]
              Expect.equal (settle "Pell attacks the ogre" struck) struck "the player said attack"
          }

          test "other attacks stay attacks" {
              let kept input actor (current: World) =
                  let action = act actor "the blow" (Attack(ogre, None))
                  Expect.equal (CastChoice.smites current input [ action ]) [ action ] input

              kept "I hit the ogre" pell plain
              kept "I hit the ogre and save my smite" pell plain
              kept "I hit the ogre without smiting" pell plain
              kept "I don't want to smite, just hit the ogre" pell plain
              kept "Pell says \"I will smite you\" and hits the ogre" pell plain
              kept "I smite the ogre" rhea plain

              kept
                  "I smite the ogre"
                  pell
                  (plain |> spend pell (Spellcasting.slotPool 1) |> spend pell (Spellcasting.slotPool 2))
          }

          test "the word counts only in the hero's own act" {
              let struck = [ attack "Pell attacks the ogre" ]

              let smitten input = Expect.equal (settle input struck |> kinds) [ smite "divine-smite" ] input

              let kept input = Expect.equal (settle input struck) struck input

              smitten "Pell steps in front of Rhea and smites the ogre"
              smitten "Rhea hides, and Pell smites the ogre"
              smitten "Rhea hides and I smite the ogre"
              smitten "Pell strikes the ogre, smiting it"
              smitten "Pell, smite the ogre while Rhea casts searing smite"

              kept "Pell hits the ogre while Rhea smites the wolf"
              kept "Pell hits the ogre as Rhea smites the wolf"
              kept "Pell hits the ogre and then Rhea, too, will smite it"
              kept "Pell hits the ogre. The priest smites the wolf"
              kept "Pell hits the ogre while she smites the wolf"
              kept "Pell hits the ogre instead of using a smite"
              kept "Pell hits the ogre and refuses to smite"
          }

          test "of two attacks by one hero, the one whose words say smite is the smite" {
              let wolf = act pell "Pell hits the wolf" (Attack(wolfId, None))
              let ogres = attack "Pell smites the ogre"

              Expect.equal
                  (settle "Pell hits the wolf and smites the ogre" [ wolf; ogres ] |> kinds)
                  [ wolf.Kind; smite "divine-smite" ]
                  "not the first one"
          }

          test "with several smites known and none named it is Divine Smite" {
              let known = plain.Characters[pell].Spells |> Option.defaultValue Set.empty
              Expect.isTrue (Set.isSubset (set [ "divine-smite"; "searing-smite"; "shining-smite" ]) known) "all three"

              Expect.equal
                  (settle "I smite the ogre" [ attack "Pell attacks the ogre" ] |> kinds)
                  [ smite "divine-smite" ]
                  "the default"
          }

          test "an attack and a smite at one foe are one swing" {
              let both =
                  [ attack "Pell swings at the ogre"; cast pell "Pell smites the ogre" "divine-smite" [ ogre ] ]

              Expect.equal (settle "I swing at the ogre and smite it" both |> kinds) [ smite "divine-smite" ] "one"

              let other = act pell "Pell hits the wolf" (Attack(wolfId, None))

              Expect.equal
                  (settle "I hit the wolf and smite the ogre" [ other; both[1] ] |> kinds)
                  [ other.Kind; smite "divine-smite" ]
                  "another foe is another blow"
          } ]
