/// A weapon that a hero throws or drops in a fight (#535, docs/design/thrown-weapons.md).
module RPGGen.Core.Tests.ThrowsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private banditId = CharacterId "bandit"
let private daggerId = ItemId "dagger"
let private here = world.PartyLocation

let private weapon id name key count : Event =
    ItemCreated
        { Id = ItemId id
          Name = name
          Kind = Weapon key
          Description = ""
          Holder = HeldBy miraId
          Quantity = count
          Tags = Set.empty }

let private sword = world.Items.Values |> Seq.find (fun item -> item.Kind = Weapon "shortsword")

/// Mira with a shortsword ready, and a dagger at her belt; Bram; a bandit within reach.
let private fightAt zone =
    let built, _ = apply world [ npc "Bandit" (Some "bandit") ]

    let combatant id side initiative zone =
        { Id = id
          Side = side
          Initiative = initiative
          Zone = zone }

    Evolve.fold
        built
        [ AttitudeChanged(banditId, Hostile)
          weapon "dagger" "Dagger" "dagger" 1
          FightBegan
              { Round = 1
                Order =
                  [ combatant miraId PartySide 20 None
                    combatant bramId PartySide 15 None
                    combatant banditId FoeSide 5 (Some zone) ]
                Timers = []
                StartedOnPage = 3
                Fled = None
                Edges = None } ]

let private fight = fightAt Close

let private order actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private said intent = order miraId intent (NoRoll "a small thing")
let private blow weapon intent = order miraId intent (Attack(banditId, weapon))
let private throwing = blow (Some daggerId) "Mira hurls her dagger at the bandit."
let private guards actor = order actor "keeps on guard" (Dodge "on guard")

/// One round, Mira's dice given.
let private play rolls (current: World) orders =
    let streams id = Rng.fixedRolls (if id = miraId then rolls else [])
    Round.round streams Set.empty current (orders @ [ guards bramId; guards banditId ])

let private holderOf (current: World) id = current.Items[id].Holder
let private holder (current: World) = holderOf current daggerId
let private ready (current: World) = current.Characters[miraId].Equipped

let private struckName (outcome: RoundOutcome) =
    outcome.Rolls
    |> List.tryPick (function
        | Attacked(who, _, name, _, _, _, _, _) when who = miraId -> Some name
        | _ -> None)

/// The dagger thrown last round, as the next one begins.
let private afterThrow = lazy (play [ 2 ] fight [ throwing ]).World
let private back (current: World) = Evolve.fold current (Throws.returned current)

/// The Resolver's op that lays a weapon down, as a round page applies it.
let private layDown current id =
    let applied =
        Decide.applyInOrder { ctx [ 4 ] with RoundPage = true } current [ TransferItem(id, Destination "here") ]

    Expect.isEmpty applied.Rejected "the op is taken"
    applied

let private laidDown = lazy (layDown fight daggerId).World


[<Tests>]
let words =
    let thrown current (action: PlannedAction) =
        Throws.thrown current current.Characters[miraId] action |> Option.map _.Name

    testList
        "the words that throw a weapon (#535)"
        [ test "thrown at something" {
              for intent in
                  [ "Mira hurls her dagger at the bandit."
                    "throws a dagger at the bandit"
                    "lob the dagger at the bandit"
                    "flings the small dagger at him"
                    "tries to throw her dagger at his shoulder"
                    "ducks low, then throws the dagger at him" ] do
                  Expect.equal (thrown fight (blow (Some daggerId) intent)) (Some "Dagger") intent

              Expect.equal
                  (thrown fight (blow None "hurls her sword at the bandit"))
                  (Some "Shortsword")
                  "a short name, not in the plan"
          }

          test "in doubt it stays in hand" {
              for intent in
                  [ "Mira grabs a rock and hurls it at the bandit"
                    "picks up a stone and throws it at the bandit"
                    "lights a flask of oil and throws it at the bandit"
                    "takes off her cloak and throws it over the bandit"
                    "snatches a torch from the wall and tosses it into the hay"
                    "conjures a bolt of fire and hurls it at the bandit"
                    "sheathes her shortsword, grabs a rock and hurls it at the bandit"
                    "throws up her shortsword to parry the blow"
                    "throws her shortsword up to block"
                    "tosses her shortsword from hand to hand"
                    "tosses her shortsword up and catches it"
                    "throws the weight of her shortsword at the bandit"
                    "launches a thrust of her shortsword at the bandit"
                    "drops the tip of her shortsword and waits"
                    "drops the point of her sword"
                    "throws herself at the bandit"
                    "throws open the door with her shortsword"
                    "drops to one knee, shortsword raised"
                    "drops back"
                    "lets go of the rope"
                    "drops the rope and draws her shortsword"
                    "throws a feint with her shortsword"
                    "drops her guard"
                    "sets her shortsword down on the bandit's skull"
                    "pretends to throw her shortsword at the bandit"
                    "threatens to throw her shortsword at the bandit"
                    "readies to throw her shortsword at the bandit"
                    "does not drop her shortsword"
                    "tosses her shortsword to Bram"
                    "stabs the bandit with her shortsword"
                    "throws her hat at the bandit and strikes with her shortsword"
                    "throws the bandit's shortsword back at him"
                    "drops her shortsword to show that she means no harm" ] do
                  for kind in
                      [ Attack(banditId, Some sword.Id)
                        Attack(banditId, None)
                        Cast(SpellId "fire-bolt", [ banditId ])
                        Dodge "on guard"
                        NoRoll "a small thing" ] do
                      Expect.isNone (thrown fight (order miraId intent kind)) $"{intent}, {kind}"
          }

          test "of two daggers, the one that the blow is made with" {
              let two = Evolve.fold fight [ weapon "other" "Silvered Dagger" "dagger" 1 ]
              let id = ItemId "other"
              let intent = "hurls her dagger at the bandit"
              Expect.equal (thrown two (blow (Some id) intent)) (Some "Silvered Dagger") "by the plan"
              Expect.equal (thrown two (blow (Some daggerId) intent)) (Some "Dagger") "and the other"
          }

          test "one of a stack is not moved" {
              let many = Evolve.fold fight [ weapon "javelins" "Javelins" "javelin" 8 ]

              Expect.isNone
                  (thrown many (blow (Some(ItemId "javelins")) "throws the javelins at the bandit"))
                  "eight stay"
          } ]

[<Tests>]
let played =
    testList
        "a weapon thrown in a round (#535)"
        [ test "a throw, hit or miss, leaves it on the ground, and never with the foe" {
              for roll in [ 2; 18 ] do
                  let outcome = play [ roll; 1 ] fight [ throwing ]
                  Expect.equal (holder outcome.World) (InLocation here) $"on the ground, rolled {roll}"

                  Expect.equal
                      (outcome.World.Lying.TryFind daggerId)
                      (Some
                          { Owner = miraId
                            WasReady = false
                            IsThrown = true })
                      "hers still"

                  Expect.equal (Evolve.fold fight outcome.Events) outcome.World "the log folds to the same state"
                  Expect.isEmpty (Invariants.check fight outcome.World) "the state is sound"
          }

          test "a weapon in hand is out of hand" {
              let outcome = play [ 2 ] fight [ blow (Some sword.Id) "hurls her shortsword at the bandit" ]
              Expect.isFalse ((ready outcome.World).Contains sword.Id) "no longer ready"
              Expect.isEmpty (Invariants.check fight outcome.World) "the state is sound"
          }

          test "nothing is thrown when the blow is refused" {
              let refused = play [] fight [ order miraId throwing.Intent (Attack(bramId, Some daggerId)) ]
              Expect.isTrue (refused.Rolls |> List.exists _.IsRefused) "refused"
              Expect.equal (holder refused.World) (HeldBy miraId) "in hand"
          }

          test "as the next round begins it is in hand again, whatever she does" {
              for next in
                  [ blow (Some daggerId) "stabs the bandit with her dagger"
                    blow (Some sword.Id) "strikes with a heavy blow from her shortsword"
                    order miraId "leaps over the bandit" (Check("a leap", SkillCheck Acrobatics, Medium, Normal, None))
                    said "shouts at the bandit to yield" ] do
                  let page =
                      Combat.playRoundWith None 7UL 5 afterThrow.Value [] [] [ next; guards bramId ]
                      |> Option.defaultWith (fun () -> failtest "a round")

                  Expect.equal (List.head page.Outcome.Events) (ItemTransferred(daggerId, HeldBy miraId)) next.Intent
                  Expect.equal (holder page.Outcome.World) (HeldBy miraId) next.Intent
                  Expect.isEmpty page.Outcome.World.Lying next.Intent

                  Expect.equal
                      (Evolve.fold afterThrow.Value page.Outcome.Events)
                      page.Outcome.World
                      $"the log folds to the same state: {next.Intent}"
          }

          test "of two weapons ready, the thrown one comes back ready" {
              let both = Evolve.fold fight [ Equipped(miraId, daggerId) ]

              for thrower in [ throwing; blow (Some sword.Id) "hurls her shortsword at the bandit" ] do
                  let thrown = (play [ 2 ] both [ thrower ]).World
                  Expect.notEqual (ready thrown) (ready both) "one is out of hand"
                  Expect.equal (ready (back thrown)) (ready both) "the next round"

                  Expect.equal
                      (ready (Evolve.fold thrown (Clock.endFight thrown FightEnd.Won)))
                      (ready both)
                      "after the fight"
          } ]

/// Mira's attack roll, if she made one.
let private rolled (outcome: RoundOutcome) =
    outcome.Rolls
    |> List.tryPick (function
        | Attacked(who, _, _, d20, _, _, _, _) when who = miraId -> Some d20
        | _ -> None)

let private zoneOf (current: World) =
    current.Combat.Value.Order |> List.find (fun other -> other.Id = banditId) |> _.Zone

[<Tests>]
let distance =
    let advantage outcome = rolled outcome |> Option.map _.Advantage
    let javelinsId = ItemId "javelins"

    testList
        "how far a throw goes (#540)"
        [ test "a foe a move away: thrown from where she stands, on an even roll" {
              let outcome = play [ 10; 10 ] (fightAt Near) [ throwing ]
              Expect.equal (advantage outcome) (Some Normal) "even"
              Expect.equal (zoneOf outcome.World) (Some Near) "nobody moves in"
              Expect.equal (holder outcome.World) (InLocation here) "it flew"
          }

          test "a foe far off: thrown with Disadvantage, not a turn of closing in" {
              let outcome = play [ 10; 10; 1 ] (fightAt Far) [ throwing ]
              Expect.equal (advantage outcome) (Some Disadvantage) "long range"
              Expect.equal (zoneOf outcome.World) (Some Far) "nobody moves in"
              Expect.equal (holder outcome.World) (InLocation here) "it flew"
          }

          test "a foe within reach: Disadvantage, unless that foe cannot act" {
              Expect.equal (advantage (play [ 10; 10; 1 ] fight [ throwing ])) (Some Disadvantage) "crowded"

              let stunned = Evolve.fold fight [ ConditionAdded(banditId, Stunned, None) ]
              Expect.equal (advantage (play [ 10; 10; 1 ] stunned [ throwing ])) (Some Advantage) "a stunned foe"
          }

          test "a stab with the same dagger is as before" {
              let stab = blow (Some daggerId) "stabs the bandit with her dagger"
              let near = play [ 10; 1 ] (fightAt Near) [ stab ]
              Expect.equal (advantage near) (Some Normal) "even"
              Expect.equal (zoneOf near.World) (Some Close) "she moves in"
              Expect.isTrue ((play [] (fightAt Far) [ stab ]).Rolls |> List.exists _.IsClosed) "she closes in"
          }

          test "one of a stack flies too, and the stack stays whole" {
              let many = Evolve.fold (fightAt Near) [ weapon "javelins" "Javelins" "javelin" 8 ]
              let outcome = play [ 10; 1 ] many [ blow (Some javelinsId) "hurls a javelin at the bandit" ]
              Expect.equal (zoneOf outcome.World) (Some Near) "nobody moves in"
              Expect.equal (holderOf outcome.World javelinsId) (HeldBy miraId) "with her"
              Expect.equal outcome.World.Items[javelinsId].Quantity 8 "eight"
          }

          test "the dice: the weapon's own if it is made to be thrown, else those of any thing at hand" {
              let current =
                  Evolve.fold
                      (fightAt Near)
                      [ weapon "spear" "Spear" "spear" 1; weapon "blade" "Longsword" "longsword" 1 ]

              let bram id =
                  Throws.lineOf
                      current
                      { current.Characters[bramId] with
                          Equipped = Set.empty }
                      id

              let thrown id =
                  { Throws.inHand (Some(ItemId id)) with
                      IsThrown = true }

              let inReach, spear = bram (Throws.inHand (Some(ItemId "spear"))), bram (thrown "spear")
              Expect.equal inReach.Damage.Sides 8 "both hands on it"

              Expect.equal
                  (spear.Damage.Sides, spear.ToHit, spear.Ranged)
                  (6, inReach.ToHit, true)
                  "one hand, Strength still"

              let sword = bram (thrown "blade")

              Expect.equal
                  (sword.Damage.Sides, sword.DamageType, sword.Ranged)
                  (4, Slashing, true)
                  "a makeshift missile"

              Expect.equal sword.ToHit (Sheet.modifier current.Characters[bramId] Strength) "with no proficiency"
          }

          test "planned with no weapon, the throw is made with the one that flies" {
              let outcome = play [ 10; 1 ] (fightAt Near) [ blow None "hurls her dagger at the bandit" ]
              Expect.equal (struckName outcome) (Some "thrown Dagger") "not a fist"
          }

          test "with no order in the next round she strikes by hand: a throw is never repeated by default" {
              let page =
                  Combat.playRoundWith None 7UL 5 afterThrow.Value [] [ throwing ] [ guards bramId ]
                  |> Option.defaultWith (fun () -> failtest "a round")

              let order = page.Orders |> List.find (fun order -> order.Actor = miraId)
              Expect.isTrue order.Kind.IsAttack "she goes on fighting"
              Expect.isFalse (Throws.blowOf (back afterThrow.Value) order (Some daggerId)).IsThrown order.Intent
          }

          test "a throw that begins the fight leaves the foe a move away" {
              let calm = { fight with Combat = None }
              let start orders = Combat.partyAttacks 7UL 3 calm orders
              Expect.equal (start [ throwing ]) [ banditId, Near ] "a throw"

              let bramStrikes = order bramId "strikes the bandit" (Attack(banditId, None))
              Expect.equal (start [ throwing; bramStrikes ]) [ banditId, Close ] "and a blow by hand"
          } ]

[<Tests>]
let laid =
    testList
        "a weapon laid down in a fight (#535)"
        [ test "it stays there while its owner does something else" {
              Expect.equal (holder (back laidDown.Value)) (InLocation here) "as the round begins"

              for next in
                  [ blow None "punches the bandit"
                    blow (Some sword.Id) "strikes with her shortsword"
                    said "keeps her hands up" ] do
                  Expect.equal (holder (play [ 2 ] laidDown.Value [ next ]).World) (InLocation here) next.Intent
          }

          test "a ready one is ready again, by a blow with it or after the fight" {
              let laid = layDown fight sword.Id
              Expect.isFalse ((ready laid.World).Contains sword.Id) "out of hand"
              Expect.equal (Evolve.fold fight laid.Events) laid.World "the log folds to the same state"
              Expect.isEmpty (Invariants.check fight laid.World) "the state is sound"

              let struck = play [ 2 ] laid.World [ blow (Some sword.Id) "strikes the bandit with her shortsword" ]
              Expect.equal (ready struck.World) (ready fight) "by a blow"

              let won = Evolve.fold laid.World (Clock.endFight laid.World FightEnd.Won)
              Expect.equal (ready won) (ready fight) "after the fight"
          }

          test "a blow with it picks it up, at no cost" {
              let outcome = play [ 18; 1 ] laidDown.Value [ blow (Some daggerId) "stabs him" ]
              Expect.equal (struckName outcome) (Some "Dagger") "she strikes with it"
              Expect.equal (holder outcome.World) (HeldBy miraId) "in hand"
              Expect.isEmpty outcome.World.Lying "nothing lies there"
          }

          test "a blow that carries a spell picks up the weapon that its words name" {
              let smite intent = order miraId intent (Cast(SpellId "divine-smite", [ banditId ]))

              Expect.contains
                  (Throws.takenUp laidDown.Value (smite "strikes with a heavy blow from her dagger"))
                  (ItemTransferred(daggerId, HeldBy miraId))
                  "her dagger"

              Expect.isEmpty (Throws.takenUp laidDown.Value (smite "strikes him with the Shortsword")) "the sword"
          }

          test "the weapon check leaves a blow with it" {
              let again = blow (Some daggerId) "strikes at the bandit"
              Expect.equal (AttackChoice.ownWeapon laidDown.Value "" again) again "as it is"
          } ]

[<Tests>]
let after =
    let thrown = afterThrow.Value
    let ended ending = Evolve.fold thrown (Clock.endFight thrown ending)

    testList
        "a weapon after the fight (#535)"
        [ test "it is with its owner again when the party holds the field" {
              for ending in [ FightEnd.Won; FightEnd.Routed ] do
                  let laid = Evolve.fold laidDown.Value (Clock.endFight laidDown.Value ending)
                  Expect.equal (holder laid) (HeldBy miraId) $"laid down, {ending}"
                  let world = ended ending
                  Expect.equal (holder world) (HeldBy miraId) $"{ending}"
                  Expect.isEmpty world.Lying "nothing is kept in mind"
                  Expect.isEmpty (Invariants.check thrown world) "the state is sound"
          }

          test "it stays where it lies when the party does not" {
              for ending in [ FightEnd.Fled; FightEnd.Surrendered; FightEnd.PartyFell ] do
                  Expect.equal (holder (ended ending)) (InLocation here) $"{ending}"
          }

          test "the throw that fells the last foe" {
              let weak =
                  { fight with
                      Characters =
                          fight.Characters.Change(
                              banditId,
                              Option.map (fun foe ->
                                  { foe with
                                      Hp = { foe.Hp with Current = 1 } })
                          ) }

              let felling =
                  [ 1UL .. 20UL ]
                  |> List.choose (fun seed ->
                      Combat.playRoundWith None seed 4 weak [] [] [ throwing; guards bramId ]
                      |> Option.map (fun page ->
                          let closing = Combat.close page.Outcome.World

                          { page.Outcome with
                              World = Evolve.fold page.Outcome.World closing })
                      |> Option.filter (fun outcome -> outcome.World.Combat.IsNone))

              Expect.isNonEmpty felling "some throws fell it"

              for outcome in felling do
                  Expect.contains outcome.Events (ItemTransferred(daggerId, InLocation here)) "it flew"
                  Expect.equal (holder outcome.World) (HeldBy miraId) "and is hers"
          }

          test "a hero who is down has it too, and one who took it up keeps it" {
              let down = Evolve.fold thrown (LifeChanged(miraId, Down) :: Clock.endFight thrown FightEnd.Won)

              Expect.equal (holder down) (HeldBy miraId) "hers"
              let taken = Evolve.fold thrown [ ItemTransferred(daggerId, HeldBy bramId) ]
              Expect.isEmpty taken.Lying "no longer lying"
              Expect.equal (holder (Evolve.fold taken (Clock.endFight taken FightEnd.Won))) (HeldBy bramId) "his now"
          } ]

[<Tests>]
let guard =
    let judged current op =
        match Throws.dropMoved current [ op ] with
        | [ _ ], [], [] -> "kept"
        | [], [ _ ], [] -> "again"
        | [], [], [ _ ] -> "refused"
        | other -> failtest $"{other}"

    let toward target = TransferItem(daggerId, Destination target)

    testList
        "the Resolver and a weapon on the ground (#535)"
        [ test "no foe has it, and it does not break" {
              for current in [ afterThrow.Value; laidDown.Value ] do
                  for op in [ toward "bandit"; DestroyItem(daggerId, "it breaks") ] do
                      Expect.equal (judged current op) "refused" $"{op}"
          }

          test "to say again that it lies there is no fault" {
              for place in [ "here"; Id.location here ] do
                  Expect.equal (judged afterThrow.Value (toward place)) "again" place
          }

          test "to make it again on the ground is no fault, and there is one dagger" {
              let made key destination =
                  CreateItem
                      { Name = "Dagger"
                        Description = "A small blade in the mud."
                        Category = ItemCategory.Weapon
                        SrdKey = Some key
                        Worth = None
                        Destination = Destination destination
                        Quantity = 1 }

              for place in [ "here"; Id.location here ] do
                  Expect.equal (judged afterThrow.Value (made "dagger" place)) "again" place

              Expect.equal (judged afterThrow.Value (made "dagger" "bandit")) "kept" "a foe has a dagger too"
              Expect.equal (judged afterThrow.Value (made "dagger" "new-robber")) "kept" "or one whom the answer makes"
              Expect.equal (judged afterThrow.Value (made "longsword" "here")) "kept" "another weapon"
              Expect.equal (judged world (made "dagger" "here")) "kept" "nothing was thrown"
          }

          test "a hero may take it" {
              for hero in [ "mira"; "bram" ] do
                  Expect.equal (judged afterThrow.Value (toward hero)) "kept" hero
          }

          test "other things are none of its business" {
              Expect.equal (judged fight (toward "bandit")) "kept" "a dagger in hand"
              Expect.equal (judged afterThrow.Value (TransferItem(sword.Id, Destination "bram"))) "kept" "a sword"
          } ]

[<Tests>]
let calm =
    let toGround = TransferItem(sword.Id, Destination "here")

    /// A page with no fight on: the hero's order, then the Resolver's ops.
    let page current intent ops =
        let applied = Decide.applyInOrder (ctx [ 4 ]) current ops
        Expect.isEmpty applied.Rejected "the ops are taken"

        let orders = [ order miraId intent (Impossible "nobody is there") ]
        let events = Throws.marked current orders applied.Events
        let after = Evolve.fold current events
        Expect.isEmpty (Invariants.check current after) "the state is sound"
        after

    let throws = "Mira hurls her shortsword at the thing in the dark"
    let next current = Evolve.fold current (Throws.returned current)

    testList
        "a weapon thrown with no fight on (#554)"
        [ test "it lies there on that page, and is in hand and ready on the next" {
              let after = page world throws [ toGround ]
              Expect.equal (holderOf after sword.Id) (InLocation here) "on the ground"
              Expect.isFalse ((ready after).Contains sword.Id) "out of hand"

              let later = next after
              Expect.equal (holderOf later sword.Id) (HeldBy miraId) "in hand"
              Expect.equal (ready later) (ready world) "ready"
              Expect.isEmpty later.Lying "nothing is left to give back"
              Expect.isEmpty (Throws.returned later) "once"
          }

          test "also when the party goes on after the throw, or a fight begins" {
              let stair =
                  LocationCreated
                      { world.Locations[here] with
                          Id = LocationId "stair-below"
                          Exits = [] }

              let left =
                  Evolve.fold
                      (page world throws [ toGround ])
                      [ stair; PartyMoved(LocationId "stair-below", world.Party) ]

              Expect.equal (holderOf (next left) sword.Id) (HeldBy miraId) "taken along"

              let fight =
                  FightBegan
                      { Round = 1
                        Order = []
                        Timers = []
                        StartedOnPage = 3
                        Fled = None
                        Edges = None }

              let orders = [ order miraId throws (Impossible "nobody is there") ]

              let moved =
                  [ fight; Unequipped(miraId, sword.Id); ItemTransferred(sword.Id, InLocation here) ]
                  |> Throws.marked world orders

              Expect.equal (ready (next (Evolve.fold world moved))) (ready world) "as the next round begins"
          }

          test "a gift, and a thing thrown away, laid down or given up, stay gone" {
              let stays intent ops =
                  let after = page world intent ops
                  Expect.isEmpty (Throws.returned after) intent

              stays "Mira throws her shortsword at Bram's hands" [ TransferItem(sword.Id, Destination "bram") ]

              for intent in
                  [ "Mira throws her shortsword into the sea"
                    "Mira tosses her shortsword away"
                    "Mira tosses the shortsword back up the stairs to the robber"
                    "Mira throws her shortsword at the guard's feet"
                    "Mira hurls her shortsword at the ground"
                    "Mira lays her shortsword on the altar"
                    "Mira looks about her" ] do
                  stays intent [ toGround ]
          }

          test "a throw that the Resolver does not write leaves it in hand, with no mark" {
              let after = page world throws []
              Expect.equal after world "nothing changed"
          } ]

/// A throw that was made stays made, though a blow of other words is refused beside it (#582).
[<Tests>]
let besideKick =
    testList
        "a throw beside a refused blow (#582)"
        [ test "the dagger thrown at the rope is gone from her hand" {
              let throw =
                  order
                      miraId
                      "Mira hurls her dagger at the bandit"
                      (Check("a throw", SkillCheck Acrobatics, Medium, Normal, None))

              let outcome = play [ 15; 15; 1; 1 ] fight [ throw; blow None "Mira kicks the bandit" ]
              Expect.contains outcome.Rolls (Refused(miraId, "one action per round")) "the kick is refused"
              Expect.notEqual (holder outcome.World) (HeldBy miraId) "the dagger was thrown"
          } ]

/// A throw that is refused beside another act of the same words (#517) is not made, so nothing leaves the hand (#535).
[<Tests>]
let refusedThrow =
    let refused intent kind =
        test $"the weapon stays in hand: {intent}" {
            let outcome = play [ 15; 15; 1; 1 ] fight [ order miraId intent kind; blow (Some daggerId) intent ]

            Expect.contains outcome.Rolls (Refused(miraId, "one action per round")) "the throw is refused"
            Expect.equal (holder outcome.World) (HeldBy miraId) "so nothing left her hand"
        }

    testList
        "a throw refused beside another act (#535, #517)"
        [ refused
              "Mira looks for an opening and hurls her dagger at the bandit."
              (Check("an opening", SkillCheck Perception, Difficulty.Easy, Normal, None))
          refused
              "Mira slips into the shadows and hurls her dagger at the bandit."
              (Check("the shadows", SkillCheck Stealth, Difficulty.Easy, Normal, None)) ]
