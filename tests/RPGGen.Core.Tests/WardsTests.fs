/// Spells that guard or quicken somebody in a fight, and when they end: Sanctuary, Invisibility, Haste and Magic Weapon
/// (docs/design/what-spells-do.md).
module RPGGen.Core.Tests.WardsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture
open RPGGen.Core.Tests.MagicTests

let private bramId, private miraId, private wolfId =
    CharacterId "bram", CharacterId "mira", CharacterId "wolf"

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

/// Cass, with this spell, and a wolf that nothing kills.
let private withSpells key level spells =
    let world = worldOf key level

    { world with
        Characters =
            world.Characters
            |> Map.add
                cass
                { world.Characters[cass] with
                    Spells = Some(Set.ofList spells) }
            |> Map.add
                wolfId
                { world.Characters[wolfId] with
                    Hp = { Current = 90; Max = 90; Temp = 0 } } }

let private cast spell targets = act cass $"Cass casts {spell}" (Cast(SpellId spell, targets))

/// A page outside a fight, every die a 15.
let private page (world: World) actions =
    let outcome = Mechanics.run (Rng.fixedRolls [ 15 ]) world actions
    Expect.isFalse (outcome.Rolls |> List.exists _.IsRefused) $"%A{outcome.Rolls}"
    outcome.World

let private fighting (world: World) =
    let one id side zone initiative =
        { Id = id
          Side = side
          Initiative = initiative
          Zone = zone }

    Evolve.fold
        world
        [ FightBegan
              { Round = 1
                Order =
                  [ one cass PartySide None 20
                    one bramId PartySide None 15
                    one miraId PartySide None 12
                    one wolfId FoeSide (Some Close) 5 ]
                Timers = []
                StartedOnPage = 1
                Fled = None
                Edges = None } ]

/// A round: the wolf's dice, and 15 for everybody else.
let private round wolfDice world orders =
    let streams who = Rng.fixedRolls (if who = wolfId then wolfDice else [ 15 ])
    let outcome = Round.round streams Set.empty world orders
    outcome, RoundTurns.ofRound world outcome.World orders outcome

let private bite target = act wolfId "the wolf bites" (Attack(target, None))

let private bites (outcome: RoundOutcome) =
    outcome.Rolls
    |> List.choose (function
        | Attacked(who, target, _, d20, _, _, _, _) when who = wolfId -> Some(target, d20.Advantage)
        | _ -> None)

let private isUnseen id (world: World) = world.Characters[id].Conditions.ContainsKey Invisible
let private isWarded id (world: World) = Active.isUnder "sanctuary" world.Characters[id]

[<Tests>]
let tests =
    testList
        "spells that guard in a fight"
        [ test "Invisibility: attacks on the friend have Disadvantage, their own has Advantage, and shows them" {
              let hidden = page (withSpells "wizard" 3 [ "invisibility" ]) [ cast "invisibility" [ bramId ] ]
              Expect.isTrue (isUnseen bramId hidden) "unseen"

              let missed, _ = round [ 15 ] (fighting hidden) [ bite bramId ]
              Expect.equal (bites missed) [ bramId, Disadvantage ] "the wolf cannot see him"
              Expect.isTrue (isUnseen bramId missed.World) "to be bitten shows nobody"

              let blow = act bramId "Bram strikes the wolf" (Attack(wolfId, None))
              let struck, _ = round [ 15 ] (fighting hidden) [ blow; bite bramId ]

              let own =
                  struck.Rolls
                  |> List.choose (function
                      | Attacked(who, _, _, d20, _, _, _, _) when who = bramId -> Some d20.Advantage
                      | _ -> None)

              Expect.equal own [ Advantage ] "from nowhere"
              Expect.equal (bites struck) [ bramId, Normal ] "the wolf sees him now"
              Expect.isNone struck.World.Characters[cass].Concentration "the spell is over"
          }

          test "Invisibility ends with its Concentration, and for each friend alone" {
              let ready = withSpells "wizard" 5 [ "invisibility"; "fly"; "fire-bolt" ]

              let hidden =
                  page
                      { ready with
                          Characters =
                              ready.Characters.Add(
                                  cass,
                                  { ready.Characters[cass] with
                                      Resources = ready.Characters[cass].Resources.Remove(Spellcasting.slotPool 2) }
                              ) }
                      [ cast "invisibility" [ bramId; miraId ] ]

              Expect.isTrue (isUnseen bramId hidden && isUnseen miraId hidden) "both, with a slot of the third level"

              let after = page hidden [ act bramId "Bram strikes the wolf" (Attack(wolfId, None)) ]
              Expect.isFalse (isUnseen bramId after) "he struck"
              Expect.isTrue (isUnseen miraId after) "she did not"
              Expect.isSome after.Characters[cass].Concentration "still held for her"

              let last = page after [ act miraId "Mira strikes the wolf" (Attack(wolfId, None)) ]
              Expect.isFalse (isUnseen miraId last) "nor she"
              Expect.isNone last.Characters[cass].Concentration "nobody is left"

              let broken = Evolve.fold hidden (Spellcasting.endConcentration hidden hidden.Characters[cass] "a test")
              Expect.isFalse (isUnseen bramId broken || isUnseen miraId broken) "it is gone with the Concentration"
          }

          test "any spell shows a caster who is unseen; the one that hides them does not" {
              let own =
                  page (withSpells "wizard" 3 [ "invisibility"; "fire-bolt"; "light" ]) [ cast "invisibility" [] ]

              Expect.isTrue (isUnseen cass own) "with nobody named, the caster"

              for spell, targets in [ "light", []; "fire-bolt", [ wolfId ] ] do
                  let after = page own [ cast spell targets ]
                  Expect.isFalse (isUnseen cass after) spell
                  Expect.isNone after.Characters[cass].Concentration spell
          }

          test "Sanctuary: a foe that fails its save turns to another; one that holds firm strikes" {
              let warded = fighting (page (withSpells "cleric" 3 [ "sanctuary" ]) [ cast "sanctuary" [ bramId ] ])
              Expect.isTrue (isWarded bramId warded) "warded"

              let turned, _ = round [ 2 ] warded [ bite bramId ]
              let target, _ = List.exactlyOne (bites turned)
              Expect.notEqual target bramId "another"

              let held, _ = round [ 19 ] warded [ bite bramId ]
              Expect.equal (bites held |> List.map fst) [ bramId ] "through the ward"
              Expect.isTrue (isWarded bramId held.World) "the ward stays"

              let unwarded, _ = round [ 19 ] warded [ bite miraId ]
              Expect.isFalse (unwarded.Rolls |> List.exists _.IsChecked) "no save for one who has no ward"
          }

          test "Sanctuary: with nobody else to strike the attack is lost" {
              let warded = fighting (page (withSpells "cleric" 3 [ "sanctuary" ]) [ cast "sanctuary" [ bramId ] ])

              let alone = Evolve.fold warded [ LifeChanged(cass, Dead); LifeChanged(miraId, Dead) ]

              // The ward outlives its caster: it takes no Concentration.
              let turned, _ = round [ 2 ] alone [ bite bramId ]
              Expect.isEmpty (bites turned) "no bite"

              Expect.contains turned.Rolls (Skipped(wolfId, "the ward on Bram turns it aside")) "and why"
          }

          test "Sanctuary ends when the warded one attacks, casts or does harm, and not when they mend" {
              let warded key spells id = page (withSpells key 5 ("sanctuary" :: spells)) [ cast "sanctuary" [ id ] ]

              let fighter = warded "cleric" [] bramId

              Expect.isFalse
                  (isWarded bramId (page fighter [ act bramId "Bram strikes the wolf" (Attack(wolfId, None)) ]))
                  "a blow"

              Expect.isTrue
                  (isWarded
                      bramId
                      (page
                          fighter
                          [ act bramId "Bram looks" (Check("a look", SkillCheck Perception, Easy, Normal, None)) ]))
                  "a look"

              let healer = warded "cleric" [ "bless" ] cass
              Expect.isFalse (isWarded cass (page healer [ cast "bless" [] ])) "a spell"

              let spark target words =
                  page healer [ act cass words (UseFeature(FeatureId "divine-spark", Some target)) ]

              Expect.isFalse (isWarded cass (spark wolfId "Cass burns the wolf with a Divine Spark")) "harm"
          }

          test "Haste: 2 more Armour Class, Advantage on Dexterity saves, and a second blow" {
              let world = withSpells "wizard" 5 [ "haste" ]
              let quick = page world [ cast "haste" [ bramId ] ]
              let ac world = Checks.armorClass world world.Characters[bramId]
              Expect.equal (ac quick) (ac world + 2) "Armour Class"

              let save world = Checks.rolledWith world world.Characters[bramId] (SavingThrow Dexterity) Normal |> fst

              Expect.equal (save world, save quick) (Normal, Advantage) "the save"

              let blows world =
                  let outcome, _ =
                      round [ 15 ] (fighting world) [ act bramId "Bram strikes the wolf" (Attack(wolfId, None)) ]

                  outcome.Rolls
                  |> List.filter (function
                      | Attacked(who, _, _, _, _, _, _, _) -> who = bramId
                      | _ -> false)
                  |> List.length

              Expect.equal (blows world, blows quick) (1, 2) "blows"

              let seasoned (world: World) =
                  { world with
                      Characters =
                          world.Characters.Add(
                              bramId,
                              { world.Characters[bramId] with
                                  Level = 5 }
                          ) }

              Expect.equal (blows (seasoned world), blows (seasoned quick)) (2, 3) "one more beside Extra Attack"
          }

          test "Haste gives one blow more in a turn, also beside an Action Surge, and one Sneak Attack" {
              let count test (outcome: RoundOutcome) = outcome.Events |> List.filter test |> List.length

              let isBy name event =
                  match event with
                  | Damaged(who, _, _, reason, _) -> who = wolfId && reason.StartsWith $"{name}'s "
                  | _ -> false

              let world = withSpells "wizard" 5 [ "haste" ]
              let quick id = fighting (page world [ cast "haste" [ id ] ])
              let strike id name = act id $"{name} strikes the wolf" (Attack(wolfId, None))

              let fighter =
                  let quick = quick bramId

                  let bram =
                      { quick.Characters[bramId] with
                          Level = 2 }

                  { quick with
                      Characters =
                          quick.Characters.Add(
                              bramId,
                              { bram with
                                  Resources = ClassFeatures.pools "fighter" 2 bram.Abilities }
                          ) }

              let surged, _ =
                  round
                      [ 15 ]
                      fighter
                      [ strike bramId "Bram"; act bramId "Bram surges" (UseFeature(FeatureId "action-surge", None)) ]

              Expect.equal (count (isBy "Bram") surged) 3 "the attack, the haste, the surge"

              let isSneak event =
                  isBy "Mira" event
                  && (match event with
                      | Damaged(_, _, _, reason, _) -> reason.Contains "Sneak Attack"
                      | _ -> false)

              let quickMira = quick miraId

              let armed =
                  Evolve.fold
                      quickMira
                      [ ItemCreated
                            { Id = ItemId "test-dagger"
                              Name = "Dagger"
                              Description = "a dagger"
                              Kind = Weapon "dagger"
                              Quantity = 1
                              Tags = Set.empty
                              Holder = HeldBy miraId }
                        Equipped(miraId, ItemId "test-dagger") ]

              let sneaked, _ =
                  round [ 15 ] armed [ act miraId "Mira stabs the wolf" (Attack(wolfId, Some(ItemId "test-dagger"))) ]

              Expect.equal (count (isBy "Mira") sneaked) 2 "two blows"
              Expect.equal (count isSneak sneaked) 1 "one Sneak Attack"
          }

          test "Sanctuary: a foe that only closes in rolls no save" {
              let warded = fighting (page (withSpells "cleric" 3 [ "sanctuary" ]) [ cast "sanctuary" [ bramId ] ])
              let far = Evolve.fold warded [ ZoneChanged(wolfId, Far) ]
              let closed, _ = round [ 2 ] far [ bite bramId ]

              Expect.equal
                  (closed.Rolls |> List.filter (fun roll -> roll.IsChecked || roll.IsClosed))
                  [ Closed(wolfId, bramId, Near) ]
                  "it comes nearer, for no save"
          }

          test "Magic Weapon cast again leaves the first weapon" {
              let world = withSpells "paladin" 5 [ "magic-weapon" ]

              let twice = page (page world [ cast "magic-weapon" [ bramId ] ]) [ cast "magic-weapon" [ miraId ] ]

              let isUnder id = Active.isUnder "magic-weapon" twice.Characters[id]
              Expect.equal (isUnder bramId, isUnder miraId) (false, true) "hers alone"
          }

          test "Magic Weapon: 1 more to the attack and the damage of a weapon, not of a fist" {
              let world = withSpells "paladin" 5 [ "magic-weapon" ]
              let magical = page world [ cast "magic-weapon" [ bramId ] ]

              let blade = World.itemsHeldBy bramId world |> List.find (fun item -> item.Kind.IsWeapon) |> _.Id

              let struck world weapon =
                  match
                      Mechanics.strike
                          (Rng.fixedRolls [ 15; 3 ])
                          world
                          world.Characters[bramId]
                          world.Characters[wolfId]
                          weapon
                          []
                  with
                  | Ok(Attacked(_, _, _, d20, _, _, _, damage), _) -> d20.Total, damage
                  | other -> failtestf "%A" other

              let plain, plainDamage = struck world (Some blade)
              Expect.equal (struck magical (Some blade)) (plain + 1, plainDamage + 1) "the blade"
              Expect.equal (struck magical None) (struck world None) "a fist"
          } ]
