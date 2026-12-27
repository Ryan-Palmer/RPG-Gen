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

let private holder (current: World) = current.Items[daggerId].Holder

[<Tests>]
let words =
    let names (thrown: Item list, dropped: Item list) = thrown |> List.map _.Name, dropped |> List.map _.Name
    let of' (action: PlannedAction) = Throws.letsGo fight fight.Characters[miraId] action |> names

    testList
        "the words that let go of a weapon (#535)"
        [ test "thrown at a foe" {
              for intent in
                  [ "Mira hurls her dagger at the bandit."
                    "throws a dagger at the bandit"
                    "lob the dagger at the bandit"
                    "flings the small dagger at him"
                    "tries to throw her dagger at his shoulder"
                    "ducks low, then throws the dagger at him"
                    "draws her dagger and throws it at the bandit" ] do
                  Expect.equal (of' (blow (Some daggerId) intent)) ([ "Dagger" ], []) intent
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
                    "throws her shortsword at the bandit if he moves"
                    "does not drop her shortsword"
                    // Left to the Resolver, as on v2.
                    "tosses her shortsword to Bram" ] do
                  for kind in
                      [ Attack(banditId, Some sword.Id)
                        Attack(banditId, None)
                        Cast(SpellId "fire-bolt", [ banditId ])
                        Dodge "on guard"
                        NoRoll "a small thing" ] do
                      Expect.equal (of' (order miraId intent kind)) ([], []) $"{intent}, {kind}"
          }

          test "a blow, and anything else thrown, keeps the weapon" {
              for intent in
                  [ "stabs the bandit with her dagger"
                    "swings her dagger to throw him off balance"
                    "throws her hat at the bandit and strikes with her dagger"
                    "throws herself at the bandit, dagger first"
                    "throws her weight behind the dagger"
                    "throws up her dagger hand and stabs him"
                    "stabs him to make him drop his dagger"
                    "stabs with her dropped dagger"
                    "throws the bandit's dagger back at him" ] do
                  Expect.equal (of' (blow (Some daggerId) intent)) ([], []) intent
          }

          test "a thrown weapon that the plan does not name" {
              Expect.equal (of' (blow None "hurls the shortsword at the bandit")) ([ "Shortsword" ], []) "by its name"
          }

          test "dropped" {
              for intent in
                  [ "Mira drops her dagger to show that she means no harm."
                    "drop the dagger"
                    "drops her dagger to appear non-threatening"
                    "raises her hands and drops the dagger"
                    "raises her hands, letting go of her dagger"
                    "lays her dagger on the ground"
                    "puts down the dagger" ] do
                  Expect.equal (of' (said intent)) ([], [ "Dagger" ]) intent
          }

          test "not dropped" {
              for intent in
                  [ "orders the bandit to yield and drop his dagger"
                    "shouts at the bandit to throw down the dagger"
                    "drops to one knee, dagger raised"
                    "drops the lantern and draws her dagger"
                    "drops the dagger into her satchel"
                    "lays a hand on her dagger"
                    "sets her dagger against the rope"
                    "makes the bandit drop its dagger" ] do
                  Expect.equal (of' (said intent)) ([], []) intent
          }

          test "one weapon dropped for a blow with another" {
              Expect.equal
                  (of' (blow (Some daggerId) "drops her shortsword and stabs him with the dagger"))
                  ([], [ "Shortsword" ])
                  "the sword alone"
          }

          test "one of a stack is not moved" {
              let many = Evolve.fold fight [ weapon "javelins" "Javelins" "javelin" 8 ]
              let action = blow (Some(ItemId "javelins")) "throws a javelin at the bandit"
              Expect.equal (Throws.letsGo many many.Characters[miraId] action |> names) ([], []) "eight stay eight"
          } ]

[<Tests>]
let played =
    testList
        "a weapon let go of in a round (#535)"
        [ test "a throw, hit or miss, leaves it on the ground, and never with the foe" {
              for roll in [ 2; 18 ] do
                  let outcome = play [ roll; 1 ] fight [ throwing ]
                  Expect.equal (holder outcome.World) (InLocation here) $"on the ground, rolled {roll}"

                  Expect.equal
                      (outcome.World.Lying.TryFind daggerId)
                      (Some { Owner = miraId; WasReady = false })
                      "hers still"

                  Expect.isEmpty (Invariants.check fight outcome.World) "the state is sound"
          }

          test "a weapon in hand is out of hand" {
              let outcome = play [ 2 ] fight [ blow (Some sword.Id) "hurls her shortsword at the bandit" ]
              let mira = outcome.World.Characters[miraId]
              Expect.isFalse (mira.Equipped.Contains sword.Id) "no longer ready"
              Expect.isEmpty (Invariants.check fight outcome.World) "the state is sound"
          }

          test "nothing is thrown when the turn goes to closing in, or the blow is refused" {
              let far = play [] (fightAt Far) [ throwing ]
              Expect.isTrue (far.Rolls |> List.exists _.IsClosed) "she closes in"
              Expect.equal (holder far.World) (HeldBy miraId) "in hand"

              let refused = play [] fight [ order miraId throwing.Intent (Attack(bramId, Some daggerId)) ]
              Expect.isTrue (refused.Rolls |> List.exists _.IsRefused) "refused"
              Expect.equal (holder refused.World) (HeldBy miraId) "in hand"
          }

          test "the next blow with it picks it up, and costs nothing" {
              let thrown = (play [ 2 ] fight [ throwing ]).World
              let next = play [ 18; 1 ] thrown [ blow (Some daggerId) "stabs the bandit with her dagger" ]

              let struck =
                  next.Rolls
                  |> List.exists (function
                      | Attacked(who, _, name, _, _, _, _, _) -> who = miraId && name = "Dagger"
                      | _ -> false)

              Expect.isTrue struck "she strikes with it"
              Expect.equal (holder next.World) (HeldBy miraId) "in hand"
              Expect.isEmpty next.World.Lying "nothing lies there"
          }

          test "a hero with no order keeps attacking with the weapon thrown last round" {
              let thrown = (play [ 2 ] fight [ throwing ]).World
              let orders, _ = CombatOrders.withDefaults thrown thrown.Combat.Value [ throwing ] []
              let mine = orders |> List.find (fun action -> action.Actor = miraId)
              Expect.equal mine.Kind throwing.Kind "the same blow"
              let next = play [ 2 ] thrown [ mine ]
              Expect.isFalse (next.Rolls |> List.exists _.IsRefused) "not refused"
              Expect.equal (holder next.World) (HeldBy miraId) "in hand, and not thrown again"
          }

          test "the weapon check leaves a blow with the weapon that lies there" {
              let thrown = (play [ 2 ] fight [ throwing ]).World
              let again = blow (Some daggerId) "strikes at the bandit with his dagger"
              Expect.equal (AttackChoice.ownWeapon thrown "" again) again "as it is"
              let bandits = blow (Some(ItemId "scimitar")) "strikes with her dagger"
              Expect.equal (AttackChoice.ownWeapon thrown "" bandits).Kind again.Kind "by its name"
          }

          test "an act that does more than pick it up keeps its dice, with the weapon in hand" {
              let thrown = (play [ 2 ] fight [ throwing ]).World

              for intent, skill in
                  [ "snatches up her dagger and leaps across the chasm", Athletics
                    "grabs her dagger and hides behind the crates", Stealth
                    "takes her dagger and picks the lock of the gate", SleightOfHand
                    // The plan may lose the picking up (`rounds-throws-2`).
                    "lunges past the bandit with a dagger to find a better position", Acrobatics ] do
                  let check = order miraId intent (Check("a risk", SkillCheck skill, Hard, Normal, None))
                  Expect.equal (Throws.settlePickUp thrown check) check intent
                  let next = play [ 9 ] thrown [ check ]
                  Expect.isTrue (next.Rolls |> List.exists _.IsChecked) $"rolled: {intent}"
                  Expect.equal (holder next.World) (HeldBy miraId) $"in hand: {intent}"

              for intent in [ "leaps for the chandelier and grabs it"; "grabs the rope and swings" ] do
                  let check = order miraId intent (Check("a risk", SkillCheck Acrobatics, Hard, Normal, None))
                  Expect.equal (Throws.settlePickUp thrown check) check intent
                  Expect.equal (holder (play [ 9 ] thrown [ check ]).World) (InLocation here) $"lies there: {intent}"
          }

          test "a blow that carries a spell is made with the weapon that lies there" {
              let smite = Cast(SpellId "divine-smite", [ banditId ])
              let thrown = (play [ 2 ] fight [ blow (Some sword.Id) "hurls her shortsword at the bandit" ]).World

              let taken intent (current: World) =
                  let events, _ = Throws.pickUp current (order miraId intent smite)
                  events |> List.contains (ItemTransferred(sword.Id, HeldBy miraId))

              Expect.isTrue (taken "smites the bandit with her shortsword" thrown) "named, though she has a dagger"
              Expect.isFalse (taken "smites the bandit" thrown) "she has a dagger"
              let bare = Evolve.fold thrown [ ItemDestroyed(daggerId, "it broke") ]
              Expect.isTrue (taken "smites the bandit" bare) "her only weapon"
              Expect.isFalse (taken "smites the bandit with her bare hands" bare) "as she says"
          }

          test "of two weapons ready, the thrown one comes back ready" {
              let both = Evolve.fold fight [ Equipped(miraId, daggerId) ]
              let ready (current: World) = current.Characters[miraId].Equipped

              for thrower in [ throwing; blow (Some sword.Id) "hurls her shortsword at the bandit" ] do
                  let thrown = (play [ 2 ] both [ thrower ]).World
                  Expect.notEqual (ready thrown) (ready both) "one is out of hand"

                  Expect.equal
                      (ready (Evolve.fold thrown (Clock.endFight thrown FightEnd.Won)))
                      (ready both)
                      "after the fight"

                  let next =
                      play
                          [ 2 ]
                          thrown
                          [ { thrower with
                                Intent = "strikes at the bandit" } ]

                  Expect.equal (ready next.World) (ready both) "with the next blow"
          }

          test "picking it up needs no dice" {
              let thrown = (play [ 2 ] fight [ throwing ]).World
              let check intent = order miraId intent (Check("a scramble", SkillCheck Acrobatics, Medium, Normal, None))

              for intent in
                  [ "Mira scrambles to grab her dagger and stand up."
                    "picks up her dagger"
                    "reaches blindly for her dropped dagger"
                    "reaches down to retrieve her weapon" ] do
                  let settled = Throws.settlePickUp thrown (check intent)
                  Expect.isTrue settled.Kind.IsNoRoll intent
                  Expect.equal (holder (play [] thrown [ settled ]).World) (HeldBy miraId) intent

              let other = check "grabs the bandit's dagger"
              Expect.equal (Throws.settlePickUp thrown other) other "another's"
              Expect.equal (Throws.settlePickUp fight (check "grabs her dagger")).Kind (check "").Kind "she has it"
          }

          test "a hero whose only weapon lies there strikes with it, though no words name it" {
              let bare = Evolve.fold fight [ ItemDestroyed(daggerId, "it broke") ]
              let thrown = (play [ 2 ] bare [ blow (Some sword.Id) "hurls her shortsword at the bandit" ]).World
              let settled intent = (Throws.settlePickUp thrown (blow None intent)).Kind
              let own = Attack(banditId, Some sword.Id)
              Expect.equal (settled "Mira attacks the bandit.") own "her own"

              for intent in [ "punches the bandit"; "attacks him with a stone"; "strikes with her bare hands" ] do
                  Expect.equal (settled intent) (Attack(banditId, None)) intent

              Expect.equal
                  (Throws.settlePickUp bare (blow None "attacks")).Kind
                  (Attack(banditId, None))
                  "nothing lies there"

              let armed = (play [ 2 ] fight [ throwing ]).World

              Expect.equal
                  (Throws.settlePickUp armed (blow None "attacks")).Kind
                  (Attack(banditId, None))
                  "she has a sword"

              // A throw that the plan had as a blow with nothing.
              let orders, _ =
                  CombatOrders.withDefaults
                      thrown
                      thrown.Combat.Value
                      [ blow None "hurls the shortsword at the bandit" ]
                      []

              let mine = orders |> List.find (fun action -> action.Actor = miraId)
              Expect.equal mine.Kind own "with no order too"

              let struck =
                  (play [ 2 ] thrown [ mine ]).Rolls
                  |> List.exists (function
                      | Attacked(who, _, name, _, _, _, _, _) -> who = miraId && name = "Shortsword"
                      | _ -> false)

              Expect.isTrue struck "and the blow is made with it"
          }

          test "a hero ready with nothing has the weapon ready again" {
              let thrown = (play [ 2 ] fight [ blow (Some sword.Id) "hurls her shortsword at the bandit" ]).World
              let next = play [ 2 ] thrown [ blow (Some sword.Id) "strikes with her shortsword" ]
              Expect.isTrue (next.World.Characters[miraId].Equipped.Contains sword.Id) "ready"
          } ]

[<Tests>]
let after =
    let thrown = (play [ 2 ] fight [ throwing ]).World
    let ended ending = Evolve.fold thrown (Clock.endFight thrown ending)

    testList
        "a weapon after the fight (#535)"
        [ test "it is with its owner again when the party holds the field" {
              for ending in [ FightEnd.Won; FightEnd.Routed ] do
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
    let outcome = play [ 2 ] fight [ throwing ]
    let judged world events op = Throws.dropMoved world events [ op ] |> fun (_, _, refused) -> not refused.IsEmpty
    let toward target = TransferItem(daggerId, Destination target)

    testList
        "the Resolver and a weapon let go of (#535)"
        [ test "on its page nobody has it but another hero" {
              for op in [ toward "bandit"; toward "mira"; DestroyItem(daggerId, "it breaks") ] do
                  Expect.isTrue (judged outcome.World outcome.Events op) $"{op}"

              Expect.isFalse (judged outcome.World outcome.Events (toward "bram")) "Bram catches it"
          }

          test "to say again that it lies there is no fault" {
              for place in [ "here"; Id.location here ] do
                  Expect.equal
                      (Throws.dropMoved outcome.World outcome.Events [ toward place ])
                      ([], [ toward place ], [])
                      place
          }

          test "on a later page the hero may have it, and no foe" {
              Expect.isFalse (judged outcome.World [] (toward "mira")) "hers"
              Expect.isTrue (judged outcome.World [] (toward "bandit")) "not the bandit's"
          }

          test "other things are none of its business" {
              Expect.isFalse (judged fight [] (toward "bandit")) "a dagger in hand"

              Expect.isFalse
                  (judged outcome.World outcome.Events (TransferItem(sword.Id, Destination "bram")))
                  "a sword"
          } ]
