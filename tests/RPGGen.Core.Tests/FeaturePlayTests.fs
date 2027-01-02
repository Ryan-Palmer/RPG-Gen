/// Class features in play (#27 wiring, docs/design/class-features.md): which features the player's words offer, a use
/// on a page and in a round (a Bonus Action beside the action), and the Bardic die on a failed check.
module RPGGen.Core.Tests.FeaturePlayTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private pc name classKey abilities skills gear : Setup.PcSpec =
    { Name = name
      Pronouns = None
      Concept = classKey
      Visual = classKey
      Description = classKey
      Class = classKey
      Abilities = abilities
      Skills = skills
      Expertise = []
      Gear = gear
      GoldGp = 5 }

let private scores str dex con int wis cha =
    { Str = str
      Dex = dex
      Con = con
      Int = int
      Wis = wis
      Cha = cha }

let private greataxe: Setup.GearSpec =
    { Name = "Greataxe"
      Kind = Weapon "greataxe"
      Count = 1
      Equip = true }

let private id = CharacterId
let private una = id "una"
let private lyra = id "lyra"
let private cora = id "cora"
let private kai = id "kai"
let private pell = id "pell"
let private bramId = id "bram"
let private miraId = id "mira"
let private wolfId = id "wolf"

/// Una the barbarian, Lyra the bard, Cora the cleric, Kai the monk, Pell the paladin, Bram the fighter and Mira the
/// rogue, with a Hostile wolf and Old Tam looking on.
let private party =
    let members =
        [ pc "Una" "barbarian" (scores 16 14 14 8 12 10) [ Athletics; Survival ] [ greataxe ]
          pc "Lyra" "bard" (scores 8 14 12 10 12 16) [ Performance; Persuasion; Insight ] []
          pc "Cora" "cleric" (scores 13 10 14 8 16 12) [ Insight; Medicine ] []
          pc "Kai" "monk" (scores 10 16 12 10 14 8) [ Acrobatics; Stealth ] []
          pc "Pell" "paladin" (scores 16 10 14 8 12 14) [ Athletics; Insight ] []
          bram
          mira ]

    let events = Expect.wantOk (Setup.opening { opening with Party = members }) "a valid party"
    let built, _ = apply (Evolve.fold Evolve.empty events) [ npc "Wolf" (Some "wolf"); npc "Old Tam" None ]
    Evolve.fold built [ AttitudeChanged(wolfId, Hostile) ]

/// Everyone in the party at `level`: the level, then the pools it brings.
let private atLevel level (current: World) =
    current.Party
    |> List.fold
        (fun (soFar: World) member' ->
            let character = soFar.Characters[member']

            Evolve.fold
                soFar
                (LevelGained(member', level, character.Hp) :: ClassFeatures.levelUp character level
                 @ Spellcasting.levelUp character level))
        current

let private grownTo = atLevel
let private level2 = atLevel 2 party
let private level3 = atLevel 3 party
let private level5 = atLevel 5 party

let private who (member': CharacterId) (current: World) = current.Characters[member']
let private uses member' pool (current: World) = (who member' current).Resources[pool].Current

let private hurt amount member' (current: World) =
    Evolve.fold current (Harm.damage (who member' current) amount Piercing "a test")

let private feature key target : ActionKind = UseFeature(FeatureId key, target)

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private axe = World.itemsHeldBy una party |> List.find (fun item -> item.Name = "Greataxe") |> _.Id

let private refusals (rolls: RollResult list) =
    rolls
    |> List.choose (function
        | Refused(actor, reason) -> Some(actor, reason)
        | _ -> None)

let private attacks (rolls: RollResult list) =
    rolls
    |> List.choose (function
        | Attacked(attacker, target, _, _, _, hit, _, damage) -> Some(attacker, target, hit, damage)
        | _ -> None)

let private offeredTo (current: World) (input: string) =
    ClassFeatures.offered current input current.Party
    |> List.map (fun (character, entries) -> Id.character character.Id, entries |> List.map _.Key)

// ---------- the gate ----------

[<Tests>]
let gate =
    testList
        "features offered"
        [ test "a feature is offered to the member the words name, when they have it" {
              Expect.equal (offeredTo party "Una flies into a rage and charges the wolf.") [ "una", [ "rage" ] ] "Una"

              Expect.equal
                  (offeredTo party "Bram grits his teeth and draws on his second wind.")
                  [ "bram", [ "second-wind" ] ]
                  "Bram"

              Expect.equal
                  (offeredTo party "Pell lays her hands on Bram's wound.")
                  [ "pell", [ "lay-on-hands" ] ]
                  "only Pell has it, though Bram is named too"

              Expect.equal
                  (offeredTo party "Lyra inspires Mira with a verse.")
                  [ "lyra", [ "bardic-inspiration" ] ]
                  "Lyra"
          }

          test "a member without the feature is offered nothing, and plain words offer nothing" {
              Expect.isEmpty (offeredTo party "Mira flies into a rage.") "a rogue has no Rage"
              Expect.isEmpty (offeredTo party "Una takes courage and climbs the average cliff.") "no whole word"
              Expect.isEmpty (offeredTo party "Mira climbs the cliff while Bram holds the rope.") "no feature named"

              Expect.isEmpty
                  (offeredTo party "Bram says \"I could do with a second wind\" and sits down.")
                  "a quoted line is a character speaking"
          }

          test "with nobody named, every member who has the feature is offered it" {
              Expect.equal (offeredTo party "I fly into a rage!") [ "una", [ "rage" ] ] "only Una rages"
          }

          test "the class level gates a feature, and Channel Divinity offers each class its own effects" {
              let words = "Cora channels her divinity at the wolf while Pell channels divinity too."
              Expect.isEmpty (offeredTo party words) "nobody has it at level 1"
              Expect.equal (offeredTo level2 words) [ "cora", [ "divine-spark"; "turn-undead" ] ] "Cleric 2"

              Expect.equal
                  (offeredTo level3 words)
                  [ "cora", [ "divine-spark"; "turn-undead" ]; "pell", [ "divine-sense" ] ]
                  "Paladin 3"

              Expect.isEmpty (offeredTo party "Kai lashes out in a flurry of blows.") "no Focus at Monk 1"

              Expect.equal
                  (offeredTo level2 "Kai lashes out in a flurry of blows.")
                  [ "kai", [ "flurry-of-blows" ] ]
                  "Monk 2"

              Expect.equal
                  (ClassFeatures.offeredKeys (ClassFeatures.offered level3 words level3.Party))
                  [ "divine-sense"; "divine-spark"; "turn-undead" ]
                  "the enum: each key once, sorted"
          }

          test "every usable feature's key is unique and its data is the SRD's" {
              let keys = Features.usable |> List.map _.Key
              Expect.equal (List.distinct keys) keys "unique keys"

              let actions =
                  Features.usable |> List.filter (fun entry -> entry.Timing = Features.FullAction) |> List.map _.Key

              // SRD 5.2.1: Divine Spark and Turn Undead are Magic actions; every other one is a Bonus Action.
              // Magical Cunning's rite takes a minute (#610).
              Expect.equal actions [ "magical-cunning"; "divine-spark"; "turn-undead" ] "the Magic actions and the rite"
          } ]

// ---------- a page ----------

let private run rolls (current: World) (actions: PlannedAction list) =
    Mechanics.run (Rng.fixedRolls rolls) current actions

[<Tests>]
let pages =
    testList
        "features on a page"
        [ test "Second Wind heals and spends a use; with none left it is refused and says so" {
              let hurtBram = hurt 9 bramId party

              let outcome =
                  run [ 4 ] hurtBram [ act bramId "Bram draws on his second wind" (feature "second-wind" None) ]

              Expect.equal outcome.Rolls [ Unrolled bramId ] "no d20"
              Expect.equal (who bramId outcome.World).Hp.Current ((who bramId hurtBram).Hp.Current + 5) "1d10 (4) + 1"
              Expect.equal (uses bramId Features.Pools.secondWind outcome.World) 1 "one use left"

              let spent = Evolve.fold hurtBram [ ResourceSet(bramId, Features.Pools.secondWind, 0) ]
              // No dice: `fixedRolls []` throws on any roll.
              let refused = run [] spent [ act bramId "Bram draws on his second wind" (feature "second-wind" None) ]

              Expect.equal
                  refused.Rolls
                  [ Refused(bramId, "no Second Wind is used: Bram has none left") ]
                  "the refusal says the feature is not used"

              Expect.isEmpty refused.Events "nothing changes"
          }

          test "a feature the actor does not have is refused" {
              let outcome = run [] party [ act miraId "Mira flies into a rage" (feature "rage" None) ]
              Expect.equal outcome.Rolls [ Refused(miraId, "no Rage is used: Mira has no Rage") ] "a rogue"
          }

          test "Rage and an attack on one page: the Rage starts, then the hit carries Rage Damage" {
              let outcome =
                  run
                      [ 15; 3 ]
                      party
                      [ act una "Una flies into a rage" (feature "rage" None)
                        act una "Una hews at the wolf" (Attack(wolfId, Some axe)) ]

              Expect.isTrue (Sheet.raging (who una outcome.World)) "raging"
              Expect.equal (uses una Features.Pools.rage outcome.World) 1 "one Rage spent"
              // 1d12 (3) + 3 Strength + 2 Rage Damage.
              Expect.equal (attacks outcome.Rolls) [ una, wolfId, true, 8 ] "the hit, with Rage Damage"
              Expect.isTrue (outcome.Attacked.Contains wolfId) "the wolf was attacked"
          }

          test "Lay on Hands heals what is missing from the pool, the paladin when nobody is named" {
              let hurtBoth = party |> hurt 3 bramId |> hurt 2 pell

              let outcome =
                  run
                      []
                      hurtBoth
                      [ act pell "Pell lays her hands on Bram" (feature "lay-on-hands" (Some bramId))
                        act pell "Pell lays on hands" (feature "lay-on-hands" None) ]

              Expect.equal (who bramId outcome.World).Hp.Current (who bramId party).Hp.Current "Bram is whole"
              Expect.equal (who pell outcome.World).Hp.Current (who pell party).Hp.Current "Pell too"
              Expect.equal (uses pell Features.Pools.layOnHands outcome.World) 0 "3 + 2 of the 5"

              let unhurt =
                  run [] party [ act pell "Pell lays her hands on Bram" (feature "lay-on-hands" (Some bramId)) ]

              Expect.equal unhurt.Rolls [ Refused(pell, "no Lay on Hands is used: Bram is not hurt") ] "nothing to heal"
          }

          test "Lay on Hands ends Poisoned when the words say poison" {
              let poisoned = Evolve.fold (hurt 3 bramId party) [ ConditionAdded(bramId, Poisoned, None) ]

              let outcome =
                  run
                      []
                      poisoned
                      [ act
                            pell
                            "Pell lays her hands on Bram and draws the poison out"
                            (feature "lay-on-hands" (Some bramId)) ]

              Expect.isFalse ((who bramId outcome.World).Conditions.ContainsKey Poisoned) "cured"
              Expect.equal (who bramId outcome.World).Hp.Current (who bramId poisoned).Hp.Current "not healed"
              Expect.equal (uses pell Features.Pools.layOnHands outcome.World) 0 "5 spent"
          }

          test "Bardic Inspiration gives a die, and the holder's failed check spends it" {
              let inspired =
                  run
                      []
                      party
                      [ act lyra "Lyra inspires Mira with a verse" (feature "bardic-inspiration" (Some miraId)) ]

              Expect.equal inspired.Rolls [ Unrolled lyra ] "no d20"
              Expect.isTrue (Active.has (Inspired(0, lyra)) (who miraId inspired.World)) "Mira holds a die"

              // d20 2 + Athletics 1 against DC 15 fails; the die (a 6) is added: still short, and spent.
              let check = Check("a hard climb", SkillCheck Athletics, Medium, Normal, None)
              let climbed = run [ 2; 6 ] inspired.World [ act miraId "Mira climbs" check ]

              match climbed.Rolls with
              | [ Checked(_, _, 15, roll, false) ] -> Expect.equal roll.Total 9 "2 + 1 + the die's 6"
              | other -> failtestf "expected one failed check with the die added, got %A" other

              Expect.isFalse (Active.has (Inspired(0, lyra)) (who miraId climbed.World)) "the die is spent"

              // A 10 + 1 fails by 4; the die's 6 turns it.
              let turned = run [ 10; 6 ] inspired.World [ act miraId "Mira climbs" check ]

              match turned.Rolls with
              | [ Checked(_, _, 15, roll, true) ] -> Expect.equal roll.Total 17 "10 + 1 + 6"
              | other -> failtestf "expected the failure turned, got %A" other

              // A success keeps the die and draws no second roll.
              let kept = run [ 18 ] inspired.World [ act miraId "Mira climbs" check ]
              Expect.isTrue (Active.has (Inspired(0, lyra)) (who miraId kept.World)) "kept on a success"

              let nobody = run [] party [ act lyra "Lyra sings" (feature "bardic-inspiration" None) ]

              Expect.equal
                  nobody.Rolls
                  [ Refused(lyra, "no Bardic Inspiration is used: nobody is named to inspire") ]
                  "it needs someone"
          }

          test "Tactical Mind: a Fighter 2's failed check adds 1d10, spending Second Wind only if it then succeeds" {
              let check = Check("a hard climb", SkillCheck Athletics, Medium, Normal, None)
              let climb rolls current = run rolls current [ act bramId "Bram climbs" check ]
              let secondWind = uses bramId Features.Pools.secondWind
              let plain = climb [ 5 ] party

              let total =
                  match plain.Rolls with
                  | [ Checked(_, _, 15, roll, false) ] -> roll.Total
                  | other -> failtestf "level 1, no Tactical Mind: one failed check, got %A" other

              // d20 5 fails; the d10's 10 turns it, and a use of Second Wind is spent.
              let turned = climb [ 5; 10 ] level2

              match turned.Rolls with
              | [ Checked(_, _, 15, roll, true) ] -> Expect.equal roll.Total (total + 10) "the d10 added"
              | other -> failtestf "expected the failure turned, got %A" other

              Expect.equal (secondWind turned.World) (secondWind level2 - 1) "one use spent"
              Expect.isEmpty (Invariants.check level2 turned.World) "the world's invariants hold"

              // d20 1 with a d10 1 still fails: the roll stands as rolled and the use is kept.
              let short = climb [ 1 ] level2

              match short.Rolls with
              | [ Checked(_, _, 15, roll, false) ] -> Expect.equal roll.Total (total - 4) "no boosted total shown"
              | other -> failtestf "expected one failed check, got %A" other

              Expect.equal (secondWind short.World) (secondWind level2) "kept"
          }

          test "Uncanny Metabolism: a Monk 2 who spent Focus regains it and heals as a fight begins" {
              let ambush current =
                  let events, _ = Combat.ambush 11UL 5 current [ StartFight([ wolfId ], false, "the wolf leaps") ]
                  events, Evolve.fold current events

              let focus = uses kai Features.Pools.focusPoints
              let spent = hurt 5 kai (Evolve.fold level2 [ ResourceSet(kai, Features.Pools.focusPoints, 0) ])
              let events, begun = ambush spent
              Expect.isTrue begun.Combat.IsSome "the fight began"
              Expect.equal (focus begun) (focus level2) "Focus back"
              Expect.isGreaterThan (who kai begun).Hp.Current (who kai spent).Hp.Current "healed"
              Expect.equal (uses kai Features.Pools.uncannyMetabolism begun) 0 "once per Long Rest"

              let fresh, _ = ambush level2
              Expect.equal fresh.Length 1 "no Focus spent: only the FightBegan"
              Expect.isTrue (events.Length > 1) "the heal follows the FightBegan"

              // The usual start: a round page's first round, with initiative rolled on the page.
              let page = Combat.playRoundWith None 11UL 5 spent [ wolfId, Near ] [] [] |> Option.get

              Expect.contains
                  page.Outcome.Events
                  (ResourceSet(kai, Features.Pools.focusPoints, focus level2))
                  "Focus back on round 1"

              Expect.isTrue
                  (page.Outcome.Events
                   |> List.exists (function
                       | Healed(who', _, _) -> who' = kai
                       | _ -> false))
                  "and Kai healed"

              Expect.equal (uses kai Features.Pools.uncannyMetabolism page.Outcome.World) 0 "the use spent"
              Expect.isEmpty (Invariants.check spent page.Outcome.World) "the world's invariants hold"
              Expect.isEmpty (Invariants.check spent begun) "on the ambush too"
          }

          test "Divine Spark heals a companion and harms a foe, by code's choice" {
              let hurtBram = hurt 6 bramId level2

              let healed =
                  run
                      [ 4 ]
                      hurtBram
                      [ act cora "Cora sends a divine spark to Bram" (feature "divine-spark" (Some bramId)) ]
              // 1d8 (4) + Wisdom 3, capped at what Bram is missing.
              Expect.equal (who bramId healed.World).Hp.Current (who bramId level2).Hp.Current "healed 6 of 7"
              Expect.isEmpty healed.Attacked "nobody harmed"

              // 1d8 (5) + 3 = 8; the wolf's Constitution save (a 2) fails.
              let seared =
                  run
                      [ 5; 2 ]
                      level2
                      [ act cora "Cora sears the wolf with a divine spark" (feature "divine-spark" (Some wolfId)) ]

              match seared.Rolls with
              | [ Checked(saver, SavingThrow Constitution, _, _, false) ] -> Expect.equal saver wolfId "the wolf saves"
              | other -> failtestf "expected the wolf's failed save, got %A" other

              Expect.equal (who wolfId seared.World).Hp.Current ((who wolfId level2).Hp.Current - 8) "8 Radiant"
              Expect.isTrue (seared.Attacked.Contains wolfId) "the wolf counts as attacked"
              Expect.equal (uses cora Features.Pools.channelDivinity seared.World) 1 "one use spent"

              Expect.equal
                  (Combat.partyAttacks
                      7UL
                      3
                      level2
                      [ act cora "Cora sears the wolf" (feature "divine-spark" (Some wolfId)) ])
                  [ wolfId, Near ]
                  "a harmful feature starts the fight"

              Expect.isEmpty
                  (Combat.partyAttacks
                      7UL
                      3
                      hurtBram
                      [ act cora "Cora heals Bram" (feature "divine-spark" (Some bramId)) ])
                  "a healing one starts none"
          }

          test "Flurry of Blows outside a fight: a Focus Point and two Unarmed Strikes, never at a companion" {
              let outcome =
                  run
                      [ 15; 3 ]
                      level2
                      [ act kai "Kai lashes out at the wolf" (feature "flurry-of-blows" (Some wolfId)) ]
              // Martial Arts: 1d6 (3) + Dexterity 3, twice.
              Expect.equal (attacks outcome.Rolls) [ kai, wolfId, true, 6; kai, wolfId, true, 6 ] "two strikes"
              Expect.equal (uses kai Features.Pools.focusPoints outcome.World) 1 "one of two points"
              Expect.isTrue (outcome.Attacked.Contains wolfId) "attacked"

              let onBram = run [] level2 [ act kai "Kai lashes out" (feature "flurry-of-blows" (Some bramId)) ]

              Expect.equal
                  onBram.Rolls
                  [ Refused(kai, "no Flurry of Blows is used: Kai will not attack Bram, a companion") ]
                  "the party never fights itself"

              Expect.equal (uses kai Features.Pools.focusPoints onBram.World) 2 "no point spent"

              let onTam = run [] level2 [ act kai "Kai lashes out" (feature "flurry-of-blows" (Some(id "old-tam"))) ]
              Expect.equal (refusals onTam.Rolls |> List.map fst) [ kai ] "someone not hostile must be named"
          }

          test "Patient Defense and Step of the Wind mean nothing outside a fight" {
              let outcome =
                  run
                      []
                      level2
                      [ act kai "Kai settles into a patient defense" (feature "patient-defense" None)
                        act kai "Kai steps like the wind" (feature "step-of-the-wind" None) ]

              Expect.equal
                  (refusals outcome.Rolls |> List.map snd)
                  [ "no Patient Defense is used: there is no fight"
                    "no Step of the Wind is used: there is no fight" ]
                  "both refused"

              Expect.equal (uses kai Features.Pools.focusPoints outcome.World) 2 "no point spent"
          }

          test "the Resolver cannot spend a feature's uses with an op" {
              let _, _, rejected =
                  Decide.applyOps (ctx []) party [ SpendResource(bramId, Features.Pools.secondWind, 1) ]

              Expect.equal
                  (rejected |> List.collect _.Errors)
                  [ "a class feature's uses are spent by using it, not by an op" ]
                  "refused"
          } ]

// ---------- a round ----------

let private member' who' initiative =
    { Id = who'
      Side = PartySide
      Initiative = initiative
      Zone = None }

let private foe who' initiative zone =
    { Id = who'
      Side = FoeSide
      Initiative = initiative
      Zone = Some zone }

let private fighting (order: Combatant list) (current: World) =
    Evolve.fold
        current
        [ FightBegan
              { Round = 1
                Order = order
                Timers = []
                StartedOnPage = 3
                Fled = None
                Edges = None } ]

/// Fixed dice per combatant; drawing for anyone else fails the test.
let private dice (rolls: (CharacterId * int list) list) =
    let streams = rolls |> List.map (fun (who', values) -> who', Rng.fixedRolls values) |> Map.ofList

    fun who' -> streams.TryFind who' |> Option.defaultWith (fun () -> failtestf "no dice for %A" who')

let private wolfBites target : PlannedAction = act wolfId "the wolf bites" (Attack(target, None))

[<Tests>]
let named =
    testList
        "the commands for powers (#614)"
        [ let arena = fighting [ member' kai 18; member' una 12; foe wolfId 10 Close ] party

          let atLevel level =
              let grown (hero: Character) =
                  match hero.Class with
                  | Some key ->
                      { hero with
                          Level = level
                          Resources = Features.pools key level hero.Abilities }
                  | None -> hero

              { arena with
                  Characters = arena.Characters |> Map.map (fun _ hero -> grown hero) }

          test "a command for a power goes to the hero who has it" {
              for line, who in [ "/stun wolf", kai; "/reckless wolf", una; "/power rage", una ] do
                  match Commands.ofInput (atLevel 5) line with
                  | Some(Ok orders) -> Expect.all orders (fun order -> order.Actor = who) line
                  | Some(Error why) -> failtest $"{line}: {why}"
                  | None -> failtest line
          }

          test "the Party page says what to type" {
              let told name = (Powers.sheet (who name (atLevel 5))).Features |> List.map _.Told |> String.concat " "

              Expect.stringContains (told kai) "In a fight, type /stun and a foe's name." "Stunning Strike"
              Expect.stringContains (told una) "In a fight, type /reckless and a foe's name." "Reckless Attack"
              Expect.stringContains (told una) "Type /power rage." "Rage"
          }

          // Bram is first, so an order that names nobody is his; Uma is a second barbarian.
          let uma = id "uma"

          let brams =
              let second =
                  { who una party with
                      Id = uma
                      Name = "Uma" }

              { party with
                  Party = bramId :: uma :: (party.Party |> List.filter ((<>) bramId))
                  Characters = party.Characters.Add(uma, second) }

          let without gone (current: World) =
              { current with
                  Party = current.Party |> List.filter ((<>) gone) }

          let atWar (current: World) =
              fighting
                  [ for one in current.Party do
                        yield member' one 12
                    yield foe wolfId 10 Close ]
                  current

          let spend pool who' (current: World) = Evolve.fold current [ ResourceSet(who', pool, 0) ]

          let one = brams |> without uma
          let why current line = Expect.wantError (Commands.ofInput current line |> Option.get) line
          let orders current line = Expect.wantOk (Commands.ofInput current line |> Option.get) line
          let who' current line = orders current line |> List.map _.Actor

          test "a power beside the action is no order: its hero is asked for, and the next order is theirs" {
              let current = grownTo 2 one |> atWar

              let left line = CombatOrders.leftOutByCommand current current.Combat.Value (orders current line)

              Expect.contains (left "/power rage") una "Una has an action left"
              Expect.contains (left "/attack wolf; una: /power rage") una "Bram's blow is Bram's"

              for line in
                  [ "una: /power rage; /attack wolf"
                    "/power rage; /attack wolf"
                    "una: /power rage; /reckless wolf" ] do
                  Expect.all (who' current line) ((=) una) line
                  let left = left line
                  Expect.isFalse (List.contains una left) line
                  Expect.contains left bramId line

              Expect.equal (who' current "una: /attack wolf; /attack wolf") [ una; bramId ] "a blow ends her turn"
          }

          test "an offer meant for one hero names them" {
              let spent = grownTo 5 one |> atWar |> spend Features.Pools.focusPoints kai
              let reason = why spent "/stun wolf"
              Expect.stringContains reason "none left" "spent"
              Expect.stringContains reason "kai: /attack wolf" "not Bram's blow"
              Expect.stringContains (why spent "bram: /stun wolf") "bram: /attack wolf" "Kai has none for it either"
              Expect.stringContains (why (grownTo 5 one |> atWar) "bram: /stun wolf") "kai: /stun wolf" "the monk"
          }

          test "a power is found by loose words, and whoever has it is named" {
              for line, hero in
                  [ "/power Rage!", una
                    "/power patient defence", kai
                    "/power Patient Defense.", kai
                    "/power second", bramId ] do
                  Expect.equal (who' (grownTo 2 one |> hurt 3 bramId |> atWar) line) [ hero ] line

              let two = why (atWar brams) "/power rage"
              Expect.stringStarts two "Bram has no Rage; Uma and Una" "both"
              Expect.stringContains two "uma: /power rage" "how"
              Expect.stringContains (why brams "/power rage") "Uma and Una" "in peace too"

              Expect.stringContains (why brams "/power rage") "uma: /power rage" "a name may stand first there too"

              Expect.equal (who' (atWar brams) "una: /power rage") [ una ] "named"
              let spent = atWar brams |> spend Features.Pools.rage uma
              Expect.stringContains (why spent "/power rage") "una: /power rage" "Uma has none left"
              Expect.stringContains (why (atWar one) "/power flight") "no power called flight" "nobody's"

              Expect.stringContains
                  (why (grownTo 2 one |> atWar) "/power divine spark")
                  "in your own words"
                  "it needs a target"
          }

          test "every command that a refusal offers can be typed" {
              let party = grownTo 5 brams |> hurt 3 bramId

              let down (current: World) =
                  { current with
                      Characters = current.Characters.Add(kai, { who kai current with Life = Down }) }

              let states =
                  [ party
                    party |> spend Features.Pools.rage una
                    party |> spend Features.Pools.rage una |> spend Features.Pools.rage uma
                    party |> spend Features.Pools.focusPoints kai
                    party |> spend Features.Pools.secondWind bramId
                    down party
                    without uma party ]

              let lines =
                  [ for name in [ ""; "bram: "; "una: "; "kai: "; "cora: " ] do
                        for said in
                            [ "power rage"
                              "power second wind"
                              "power patient defense"
                              "power reckless attack"
                              "power flight"
                              "stun wolf"
                              "stun wolf with greataxe"
                              "reckless wolf with longsword"
                              "surge wolf"
                              "surge goblin" ] do
                            $"{name}/{said}" ]

              let offers (reason: string) =
                  [ for found in
                        System.Text.RegularExpressions.Regex.Matches(
                            // What follows the reason.
                            reason.Substring(reason.IndexOf ';' + 1),
                            @"(?:\b(?!in:)[a-z]+: )?/[a-z]+(?: (?!strikes)[\w<>]+)*"
                        ) do
                        if not (found.Value.Contains '<') then
                            found.Value ]

              for current in states @ List.map atWar states do
                  for line in lines do
                      match Commands.ofInput current line with
                      | Some(Error reason) ->
                          for offer in offers reason do
                              match Commands.ofInput current offer with
                              | Some(Ok _) -> ()
                              | other -> failtest $"{line} -> {reason} -> {offer}: {other}"
                      | _ -> ()

              Expect.stringContains (why (atWar party) "/power flight") "bram: /power second wind" "the words to type"
              Expect.stringContains (why (atWar party) "cora: /power rage") "uma: /power rage" "somebody's"
          }

          test "a spent power is said to be spent, and none is offered that does nothing here" {
              let current = grownTo 2 one |> spend Features.Pools.rage una

              for line in [ "/power rage" ] do
                  for current in [ current; atWar current ] do
                      let reason = why current line
                      Expect.stringContains reason "Una has none left" line
                      Expect.isFalse (reason.Contains "no power called") line

              // Nobody has another to use: the command is still known.
              let alone = { current with Party = [ una ] }

              Expect.stringContains (why alone "/power rage") "Una has none left" "the only one"

              let cleric = { grownTo 2 one with Party = [ cora ] }
              Expect.isFalse ((why cleric "/power flight").Contains "Turn Undead") "a wolf is no undead"
              Expect.isOk (Commands.parse cleric cora "/power turn undead") "typed, the story tells it"
          } ]

[<Tests>]
let rounds =
    testList
        "features in a round"
        [ test "a Bonus Action feature is played beside the action: Una rages and attacks in one round" {
              let arena = fighting [ member' una 18; foe wolfId 10 Close ] party

              let outcome =
                  Round.round
                      (dice [ una, [ 15; 3 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act una "Una flies into a rage" (feature "rage" None)
                        act una "Una hews at the wolf" (Attack(wolfId, Some axe))
                        wolfBites una ]

              Expect.isEmpty (refusals outcome.Rolls) "nothing refused"
              Expect.isTrue (Sheet.raging (who una outcome.World)) "raging"
              Expect.equal (attacks outcome.Rolls |> List.head) (una, wolfId, true, 8) "the hit, with Rage Damage"

              Expect.isTrue
                  (outcome.Events
                   |> List.exists (function
                       | FeatureStarted(starter, held) -> starter = una && held.Feature = Raging
                       | _ -> false))
                  "the Rage is an event of the round"
          }

          test "one action and one Bonus Action a round: more of either is refused" {
              let arena = fighting [ member' una 18; foe wolfId 10 Close ] party

              let outcome =
                  Round.round
                      (dice [ una, [ 15; 3 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act una "Una flies into a rage" (feature "rage" None)
                        act una "Una rages again" (feature "rage" None)
                        act una "Una hews at the wolf" (Attack(wolfId, Some axe))
                        act una "Una hews again" (Attack(wolfId, Some axe))
                        wolfBites una ]

              Expect.equal
                  (refusals outcome.Rolls)
                  [ una, "one bonus action per round"; una, "one action per round" ]
                  "the second of each"

              Expect.equal
                  (attacks outcome.Rolls |> List.filter (fun (attacker, _, _, _) -> attacker = una)).Length
                  1
                  "one attack"
          }

          test "Divine Spark is the cleric's action: an attack beside it is refused" {
              let arena = fighting [ member' cora 18; foe wolfId 10 Close ] level2

              let outcome =
                  Round.round
                      (dice [ cora, [ 5; 2 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act cora "Cora sears the wolf" (feature "divine-spark" (Some wolfId))
                        act cora "Cora swings her mace" (Attack(wolfId, None))
                        wolfBites cora ]

              Expect.equal (refusals outcome.Rolls) [ cora, "one action per round" ] "the attack"
              Expect.equal (who wolfId outcome.World).Hp.Current ((who wolfId level2).Hp.Current - 8) "the spark landed"
          }

          test "Divine Spark at a foe who fell earlier this round goes to the next (#582)" {
              let second = id "wolf-2"
              let two, _ = apply level2 [ npc "Wolf" (Some "wolf") ]
              let weak = who wolfId two

              let arena =
                  Evolve.fold
                      two
                      [ AttitudeChanged(second, Hostile)
                        Damaged(wolfId, 1, Slashing, "", { weak.Hp with Current = 1 }) ]
                  |> fighting [ member' bramId 20; member' cora 18; foe wolfId 10 Close; foe second 5 Close ]

              let sword = World.itemsHeldBy bramId arena |> List.find (fun item -> item.Kind.IsWeapon) |> _.Id

              let play orders =
                  Round.round
                      (dice [ bramId, [ 15; 5; 5 ]; cora, [ 5; 2 ]; wolfId, [ 2 ]; second, [ 2; 2 ] ])
                      Set.empty
                      arena
                      (orders
                       @ [ act bramId "Bram cuts the wolf down" (Attack(wolfId, Some sword))
                           act second "waits" (Dodge "waits") ])

              let outcome =
                  play [ act cora "Cora sears it with a divine spark" (feature "divine-spark" (Some wolfId)) ]

              Expect.isEmpty (refusals outcome.Rolls) "no lost turn"

              Expect.isLessThan
                  (who second outcome.World).Hp.Current
                  (who second arena).Hp.Current
                  "the second wolf is seared"

              Expect.equal
                  (uses cora Features.Pools.channelDivinity outcome.World)
                  (uses cora Features.Pools.channelDivinity arena - 1)
                  "one use"
          }

          test "a weapon thrown beside a Bonus Action feature is still in hand for the throw (#582)" {
              let intent = "Una rages and hurls her handaxe at the wolf"

              let arena =
                  Evolve.evolve
                      party
                      (ItemCreated
                          { Id = ItemId "handaxe"
                            Name = "Handaxe"
                            Kind = Weapon "handaxe"
                            Description = ""
                            Holder = HeldBy una
                            Quantity = 1
                            Tags = Set.empty })
                  |> fighting [ member' una 18; foe wolfId 10 Close ]

              let outcome =
                  Round.round
                      (dice [ una, [ 15; 15; 3 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act una intent (feature "rage" None)
                        act una intent (Attack(wolfId, None))
                        act wolfId "waits" (Dodge "waits") ]

              let names =
                  outcome.Rolls
                  |> List.choose (function
                      | Attacked(_, _, name, _, _, _, _, _) -> Some name
                      | _ -> None)

              Expect.equal (names |> List.map (fun name -> name.Contains "Handaxe")) [ true ] $"{names}"
              Expect.notEqual outcome.World.Items[ItemId "handaxe"].Holder (HeldBy una) "and then it lies on the ground"
          }

          test "Divine Spark on a foe ends the cleric's hiding; one that mends a friend does not (#398)" {
              let hidden =
                  Evolve.evolve
                      (fighting [ member' cora 18; member' bramId 12; foe wolfId 10 Close ] level2)
                      (EdgeWon
                          { On = cora
                            Kind = EdgeKind.Hidden
                            By = cora
                            EndsAfterRound = 9 })

              let endings target =
                  (Round.round
                      (fun _ -> Rng.fixedRolls [ 5; 2; 2; 2 ])
                      Set.empty
                      hidden
                      [ act cora "Cora's divine spark" (feature "divine-spark" (Some target))
                        act bramId "waits" (NoRoll "waits")
                        act wolfId "waits" (Dodge "waits") ])
                      .Events
                  |> List.filter _.IsEdgeEnded

              Expect.equal (endings wolfId) [ EdgeEnded(cora, EdgeKind.Hidden) ] "seen"
              Expect.isEmpty (endings bramId) "still hidden"
          }

          test "a member whose only order is a Bonus Action feature still gets code's default action" {
              let arena = fighting [ member' una 18; foe wolfId 10 Close ] party
              let fight = arena.Combat |> Option.get
              let rage = act una "Una flies into a rage" (feature "rage" None)
              let lastRound = [ act una "Una hews at the wolf" (Attack(wolfId, Some axe)) ]

              let orders, defaulted = CombatOrders.withDefaults arena fight lastRound [ rage ]
              Expect.contains defaulted una "Una is defaulted"

              Expect.equal
                  (orders |> List.filter (fun order -> order.Actor = una) |> List.map _.Kind)
                  [ rage.Kind; Attack(wolfId, Some axe) ]
                  "the Rage, then last round's attack"

              let first, _ = CombatOrders.withDefaults arena fight [] [ rage ]

              Expect.isTrue
                  (first |> List.exists (fun order -> order.Actor = una && order.Kind.IsDodge))
                  "with no attack to repeat, a Dodge (D1)"
          }

          test "Flurry of Blows follows the action and strikes its foe; a foe out of reach costs no point" {
              let arena = fighting [ member' kai 18; foe wolfId 10 Near ] level2

              let outcome =
                  Round.round
                      (dice [ kai, [ 15; 1 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act kai "Kai lashes out in a flurry" (feature "flurry-of-blows" None)
                        act kai "Kai kicks the wolf" (Attack(wolfId, None))
                        wolfBites kai ]

              Expect.isEmpty (refusals outcome.Rolls) "nothing refused"
              // The action moves in from Near; the flurry lands at Close. 1d6 (1) + Dexterity 3, three times.
              Expect.equal
                  (attacks outcome.Rolls |> List.filter (fun (attacker, _, _, _) -> attacker = kai))
                  [ kai, wolfId, true, 4; kai, wolfId, true, 4; kai, wolfId, true, 4 ]
                  "the kick, then two more strikes"

              Expect.equal (uses kai Features.Pools.focusPoints outcome.World) 1 "one point"

              let far = fighting [ member' kai 18; foe wolfId 10 Far ] level2

              let refused =
                  Round.round
                      (dice [ kai, [ 15; 1 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      far
                      [ act kai "Kai lashes out in a flurry" (feature "flurry-of-blows" (Some wolfId)) ]

              Expect.equal
                  (refusals refused.Rolls)
                  [ kai, "no Flurry of Blows is used: Wolf is not within reach" ]
                  "too far"

              Expect.equal (uses kai Features.Pools.focusPoints refused.World) 2 "no point spent"

              // On its own at a foe a move away: the first strike moves in, as an attack does.
              let alone =
                  Round.round
                      (dice [ kai, [ 15; 1 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act kai "Kai lashes out in a flurry" (feature "flurry-of-blows" (Some wolfId)) ]

              Expect.equal
                  (attacks alone.Rolls |> List.filter (fun (attacker, _, _, _) -> attacker = kai))
                  [ kai, wolfId, true, 4; kai, wolfId, true, 4 ]
                  "two strikes after moving in"

              Expect.isTrue (alone.Events |> List.contains (ZoneChanged(wolfId, Close))) "the wolf is Close now"
          }

          test "Extra Attack: two blows from level 5, the second at another foe in reach when the first fell (#600)" {
              let two =
                  Evolve.fold
                      level5
                      [ CharacterCreated
                            { (who wolfId level5) with
                                Id = id "boar"
                                Name = "Boar" } ]

              let strikes zone (wolfHp: int) (current: World) (order: PlannedAction) =
                  let current =
                      { current with
                          Characters =
                              current.Characters.Add(
                                  wolfId,
                                  { (who wolfId current) with
                                      Hp = { Current = wolfHp; Max = 40; Temp = 0 } }
                              ) }

                  let arena = fighting [ member' order.Actor 18; foe wolfId 10 zone; foe (id "boar") 9 Near ] current

                  let outcome =
                      Round.round
                          (fun _ -> Rng.fixedRolls [ 15; 3 ])
                          Set.empty
                          arena
                          [ order; act wolfId "waits" (Dodge "waits"); act (id "boar") "waits" (Dodge "waits") ]

                  attacks outcome.Rolls |> List.map (fun (_, target, _, _) -> target)

              let hews = act una "Una hews at the wolf" (Attack(wolfId, Some axe))
              Expect.equal (strikes Close 40 two hews) [ wolfId; wolfId ] "both at the wolf"
              Expect.equal (strikes Near 40 two hews) [ wolfId; wolfId ] "and after moving in"
              Expect.equal (strikes Close 1 two hews) [ wolfId ] "the boar is not within reach of an axe"
              Expect.isEmpty (strikes Far 40 two hews) "none after a turn spent closing in"
              Expect.equal (strikes Close 40 (atLevel 4 two) hews) [ wolfId ] "one at level 4"

              Expect.equal
                  (strikes Close 40 two (act cora "Cora swings at the wolf" (Attack(wolfId, None))))
                  [ wolfId ]
                  "a cleric has one"
          }

          test "the dry run that starts a fight strikes only the foe the words name (#600)" {
              let near =
                  Evolve.fold
                      level5
                      [ CharacterCreated
                            { (who wolfId level5) with
                                Id = id "boar"
                                Name = "Boar" } ]
                  |> hurt ((who wolfId level5).Hp.Current - 1) wolfId

              let hews = act una "Una hews at the wolf" (Attack(wolfId, Some axe))

              for page in 1..10 do
                  Expect.equal (Combat.partyAttacks 7UL page near [ hews ]) [ wolfId, Close ] "not the boar too"
          }

          test "a crossbow shoots once, a bow twice (#600)" {
              let shots key =
                  let held, _ =
                      apply
                          level5
                          [ CreateItem
                                { Name = "Test Bow"
                                  Description = "a bow"
                                  SrdKey = Some key
                                  Category = ItemCategory.Weapon
                                  Destination = Destination "bram"
                                  Quantity = 1
                                  Worth = None } ]

                  let bow = World.itemsHeldBy bramId held |> List.find (fun item -> item.Name = "Test Bow")

                  let outcome =
                      Round.round
                          (fun _ -> Rng.fixedRolls [ 15; 1 ])
                          Set.empty
                          (fighting [ member' bramId 18; foe wolfId 10 Near ] held)
                          [ act bramId "Bram shoots at the wolf" (Attack(wolfId, Some bow.Id))
                            act wolfId "waits" (Dodge "waits") ]

                  (attacks outcome.Rolls).Length

              Expect.equal (shots "light-crossbow", shots "shortbow") (1, 2) "Loading"
          }

          test "at level 5 a hurled handaxe lies on the ground after it, and one axe is hurled once (#582, #600)" {
              for quantity, throws, order in [ 1, 1, None; 1, 1, Some(ItemId "handaxe"); 2, 2, Some(ItemId "handaxe") ] do
                  let arena =
                      Evolve.evolve
                          level5
                          (ItemCreated
                              { Id = ItemId "handaxe"
                                Name = "Handaxe"
                                Kind = Weapon "handaxe"
                                Description = ""
                                Holder = HeldBy una
                                Quantity = quantity
                                Tags = Set.empty })
                      |> fighting [ member' una 18; foe wolfId 10 Near ]

                  let intent = "Una rages and hurls her handaxe at the wolf"

                  let outcome =
                      Round.round
                          (fun _ -> Rng.fixedRolls [ 15; 1 ])
                          Set.empty
                          arena
                          [ act una intent (feature "rage" None)
                            act una intent (Attack(wolfId, order))
                            act wolfId "waits" (Dodge "waits") ]

                  let names =
                      outcome.Rolls
                      |> List.choose (function
                          | Attacked(_, _, name, _, _, _, _, _) -> Some name
                          | _ -> None)

                  Expect.isTrue (names |> List.forall _.Contains("Handaxe")) $"{names}"
                  Expect.equal names.Length throws "throws"

                  Expect.equal
                      (outcome.World.Items[ItemId "handaxe"].Holder = HeldBy una)
                      (quantity > 1)
                      "the one axe is on the ground; of a pile another is in hand"
          }

          test "Action Surge does not throw one spear twice (#600)" {
              let held, _ =
                  apply
                      level2
                      [ CreateItem
                            { Name = "Ash Spear"
                              Description = "a spear"
                              SrdKey = Some "spear"
                              Category = ItemCategory.Weapon
                              Destination = Destination "bram"
                              Quantity = 1
                              Worth = None } ]

              let spear = World.itemsHeldBy bramId held |> List.find (fun item -> item.Name = "Ash Spear")

              let outcome =
                  Round.round
                      (fun _ -> Rng.fixedRolls [ 15; 1 ])
                      Set.empty
                      (fighting [ member' bramId 18; foe wolfId 10 Near ] held)
                      [ act bramId "Bram throws his ash spear at the wolf" (Attack(wolfId, Some spear.Id))
                        act bramId "Bram surges" (feature "action-surge" None)
                        act wolfId "waits" (Dodge "waits") ]

              Expect.equal (attacks outcome.Rolls).Length 1 "one throw"
              Expect.equal (uses bramId Features.Pools.actionSurge outcome.World) 1 "the surge is kept"
          }

          test "a smite that the first blow did not spend goes with the second (#600)" {
              let arena =
                  fighting [ member' pell 18; foe wolfId 10 Close ] level5
                  |> fun world -> Evolve.fold world [ SpellsSet(pell, set [ "divine-smite" ]) ]

              let smite = act pell "Pell smites the wolf" (Cast(SpellId "divine-smite", [ wolfId ]))

              let outcome =
                  Round.round
                      (dice [ pell, [ 2; 15; 1; 1; 1; 1; 1 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ smite; act wolfId "waits" (Dodge "waits") ]

              match attacks outcome.Rolls with
              | [ (_, _, false, _); (_, _, true, _) ] -> ()
              | other -> failtestf "a miss, then a hit, got %A" other

              Expect.equal (uses pell Features.Pools.paladinsSmite outcome.World) 0 "spent once"
          }

          test "Action Surge: one more act in the turn, once a rest, and never for nothing (#600)" {
              let arena = fighting [ member' bramId 18; foe wolfId 10 Close ] (hurt 3 bramId level2)

              let blow = act bramId "Bram punches the wolf" (Attack(wolfId, None))
              let surge = act bramId "Bram surges" (feature "action-surge" None)
              let wind = act bramId "Bram catches his breath" (feature "second-wind" None)
              let left (outcome: RoundOutcome) = uses bramId Features.Pools.actionSurge outcome.World

              let round (current: World) orders =
                  Round.round
                      (fun _ -> Rng.fixedRolls [ 15; 1 ])
                      Set.empty
                      current
                      (orders @ [ act wolfId "waits" (Dodge "waits") ])

              let again = round arena [ surge; blow; wind ]
              Expect.isEmpty (refusals again.Rolls) "beside a Bonus Action"
              Expect.equal (attacks again.Rolls).Length 2 "the same blow again"
              Expect.equal (left again) 0 "spent"

              let shove =
                  act bramId "Bram shoves the wolf" (Check("a shove", SkillCheck Athletics, Medium, Normal, None))

              let both = round arena [ blow; shove; surge ]
              Expect.isEmpty (refusals both.Rolls) "the second order is the second act"

              Expect.equal
                  ((attacks both.Rolls).Length, both.Rolls |> List.filter _.IsChecked |> List.length)
                  (1, 1)
                  "each once"

              Expect.equal
                  (refusals (round again.World [ blow; surge ]).Rolls)
                  [ bramId, "no Action Surge is used: Bram has none left" ]
                  "once a rest"

              let onGuard = round arena [ act bramId "Bram guards" (Dodge "guards"); surge ]
              Expect.equal (left onGuard) 1 "nothing to do twice, so nothing spent"

              let felled =
                  Evolve.fold
                      arena
                      (Harm.damage (who wolfId arena) ((who wolfId arena).Hp.Current - 1) Piercing "a test")

              let won = round felled [ blow; surge ]
              Expect.equal ((attacks won.Rolls).Length, left won) (1, 1) "no foe is left, so it is kept"
          }

          test "/surge: the blow and the Action Surge, for a fighter in a fight (#600)" {
              let arena = fighting [ member' bramId 18; member' una 17; foe wolfId 10 Close ] level2

              let sword = World.itemsHeldBy bramId arena |> List.find (fun item -> item.Kind.IsWeapon) |> _.Id

              Expect.equal
                  (Commands.parse arena bramId "/surge wolf" |> Result.map (List.map _.Kind))
                  (Ok [ Attack(wolfId, Some sword); feature "action-surge" None ])
                  "both"

              Expect.isError (Commands.parse arena una "/surge wolf") "a barbarian has none"
              Expect.isError (Commands.parse level2 bramId "/surge wolf") "no fight"
              Expect.isOk (Commands.ofInput arena "/attack wolf; bram: /surge wolf" |> Option.get) "in a fight line"
          }

          test "Spare the Dying makes the dying stable, and nobody else (#600)" {
              let knows = Evolve.fold level2 [ SpellsSet(cora, set [ "spare-the-dying" ]) ]

              let down =
                  Evolve.fold knows (Harm.damage (who bramId knows) (who bramId knows).Hp.Current Piercing "a test")

              let cast targets = act cora "Cora spares the dying" (Cast(SpellId "spare-the-dying", targets))
              let after current targets = Mechanics.run (Rng.fixedRolls [ 1 ]) current [ cast targets ]

              let isStable (outcome: Mechanics.Outcome) =
                  DeathSaves.isStable (DeathSaves.ofCharacter (who bramId outcome.World))

              Expect.isTrue (isStable (after down [ bramId ])) "stable"
              Expect.equal (who bramId (after down [ bramId ]).World).Life Down "but down"
              Expect.isTrue (isStable (after down [])) "with nobody named, the one who is dying"
              Expect.isNonEmpty (refusals (after knows [ bramId ]).Rolls) "nobody is dying"
          }

          test "Uncanny Dodge halves the first hit of each round, and Deflect Attacks turns one aside (#610)" {
              let two =
                  Evolve.fold
                      level5
                      [ CharacterCreated
                            { (who wolfId level5) with
                                Id = id "boar"
                                Name = "Boar" } ]

              let bites (current: World) target =
                  let arena = fighting [ foe wolfId 20 Close; foe (id "boar") 19 Close; member' target 5 ] current

                  let bite foe' = act foe' "bites" (Attack(target, None))

                  let outcome =
                      Round.round
                          (dice [ wolfId, [ 19; 4; 4; 1; 1 ]; id "boar", [ 19; 4; 4; 1; 1 ]; target, [ 1; 1; 1 ] ])
                          Set.empty
                          arena
                          [ bite wolfId; bite (id "boar"); act target "waits" (Dodge "waits") ]

                  attacks outcome.Rolls |> List.map (fun (_, _, _, damage) -> damage), outcome.World

              let whole, _ = bites (atLevel 4 two) miraId
              let halved, after = bites two miraId
              Expect.equal halved [ whole[0] / 2; whole[1] ] "the first, not the second"
              Expect.isFalse (Active.has HalvedBlow (who miraId after)) "ready again on their turn"

              let blinded = Evolve.fold two [ ConditionAdded(miraId, Blinded, None) ]
              Expect.equal (fst (bites blinded miraId)) whole "nobody dodges what they cannot see"

              // 1d10 (1), Dexterity 3 and level 5: the bite does nothing.
              let turned, _ = bites two kai
              Expect.equal turned[0] 0 "turned aside"
              Expect.isGreaterThan turned[1] 0 "one a round"
          }

          test "Stunning Strike: the foe loses one turn, whoever goes first (#610)" {
              let stun = act kai "Kai strikes to stun" (feature "stunning-strike" (Some wolfId))
              let kick = act kai "Kai kicks the wolf" (Attack(wolfId, None))

              let playing monkFirst =
                  let arena =
                      fighting
                          (if monkFirst then
                               [ member' kai 18; foe wolfId 10 Close ]
                           else
                               [ foe wolfId 10 Close; member' kai 5 ])
                          level5
                      |> fun world -> Evolve.fold world [ LevelGained(wolfId, 1, { Current = 90; Max = 90; Temp = 0 }) ]

                  let next (world: World, turns: string list) orders =
                      let outcome =
                          Round.round
                              (dice [ kai, [ 15; 1; 2; 15; 1; 15; 1 ]; wolfId, [ 2; 2 ] ])
                              Set.empty
                              world
                              orders

                      let wolf = if outcome.Rolls |> List.contains (Skipped(wolfId, "stunned")) then "lost" else "bites"

                      Evolve.fold outcome.World (Round.endRound outcome.World), turns @ [ wolf ]

                  let first = next (arena, []) [ stun; kick; wolfBites kai ]
                  Expect.equal (uses kai Features.Pools.focusPoints (fst first)) 4 "one point"
                  Expect.isTrue ((who wolfId (fst first)).Conditions.ContainsKey Stunned) "stunned"
                  let second = next first [ kick; wolfBites kai ]
                  snd (next second [ kick; wolfBites kai ])

              Expect.equal (playing true) [ "lost"; "bites"; "bites" ] "the monk first"
              Expect.equal (playing false) [ "bites"; "lost"; "bites" ] "the wolf first"
          }

          test "Stunning Strike is spent on a hit only, once a turn, beside a Flurry too (#610)" {
              let arena = fighting [ member' kai 18; foe wolfId 10 Close ] level5
              let stun = act kai "Kai strikes to stun" (feature "stunning-strike" (Some wolfId))
              let kick = act kai "Kai kicks the wolf" (Attack(wolfId, None))
              let waits = act wolfId "waits" (Dodge "waits")

              let play rolls orders =
                  Round.round (dice [ kai, rolls; wolfId, [ 1 ] ]) Set.empty arena (orders @ [ waits ])

              let missed = play [ 2; 2 ] [ stun; kick ]
              Expect.equal (uses kai Features.Pools.focusPoints missed.World) 5 "two misses cost nothing"

              // Hits, and the save is made: the foe is open for the rest of the round.
              let saved = play [ 15; 1; 19; 15; 15; 1 ] [ stun; kick ]
              Expect.equal (uses kai Features.Pools.focusPoints saved.World) 4 "one point, not two"
              Expect.isFalse ((who wolfId saved.World).Conditions.ContainsKey Stunned) "saved"
              Expect.isTrue (saved.Events |> List.exists _.IsEdgeWon) "open"

              let flurry = act kai "a flurry" (feature "flurry-of-blows" (Some wolfId))
              let both = play [ 2; 2; 15; 1; 2; 15; 15; 1 ] [ stun; kick; flurry ]
              Expect.isEmpty (refusals both.Rolls) "beside the Bonus Action"
              Expect.equal (uses kai Features.Pools.focusPoints both.World) 3 "two points"
              Expect.isTrue (both.Events |> List.contains (ConditionAdded(wolfId, Stunned, None))) "by the flurry"
          }

          test "Reckless Attack: Advantage for the blow, and for blows at the hero until their next turn (#610)" {
              let arena = fighting [ member' una 18; foe wolfId 10 Close ] party |> fun world -> atLevel 2 world
              let wild = act una "Una swings wildly" (feature "reckless-attack" (Some wolfId))
              let hews = act una "Una hews" (Attack(wolfId, Some axe))

              let round (current: World) orders =
                  Round.round (fun _ -> Rng.fixedRolls [ 2; 3; 2; 3 ]) Set.empty current (orders @ [ wolfBites una ])

              let advantages (outcome: RoundOutcome) =
                  outcome.Rolls
                  |> List.choose (function
                      | Attacked(_, _, _, roll, _, _, _, _) -> Some roll.Advantage
                      | _ -> None)

              let first = round arena [ wild; hews ]
              Expect.equal (advantages first) [ Advantage; Advantage ] "both"
              let ended = Evolve.fold first.World (Round.endRound first.World)
              Expect.equal (advantages (round ended [ hews ])) [ Normal; Normal ] "over"

              let guarding = round arena [ wild; act una "guards" (Dodge "guards") ]

              Expect.equal
                  (refusals guarding.Rolls)
                  [ una, "no Reckless Attack is used: there is no blow for it" ]
                  "nothing to be reckless with"
          }

          test "Steady Aim gives Advantage standing still, and a rogue leaves with no parting blow (#610)" {
              let aim = act miraId "Mira takes aim" (feature "steady-aim" (Some wolfId))
              let stabs = act miraId "Mira strikes" (Attack(wolfId, None))
              let waits = act wolfId "waits" (Dodge "waits")

              let play zone orders =
                  Round.round
                      (fun _ -> Rng.fixedRolls [ 2; 3 ])
                      Set.empty
                      (fighting [ member' miraId 18; foe wolfId 10 zone ] level3)
                      (orders @ [ waits ])

              let steady =
                  (play Close [ aim; stabs ]).Rolls
                  |> List.exists (function
                      | Attacked(_, _, _, roll, _, _, _, _) -> roll.Advantage = Advantage
                      | _ -> false)

              Expect.isTrue steady "Advantage"

              Expect.equal
                  (refusals (play Near [ aim; stabs ]).Rolls)
                  [ miraId, "no Steady Aim is used: there is no time to aim on the move" ]
                  "not while closing in"
          }

          test "Turn Undead: they do nothing until they are hurt, and at level 5 the light burns them (#610)" {
              let turning (current: World) =
                  let dead =
                      Evolve.fold
                          current
                          [ CharacterCreated
                                { (who wolfId current) with
                                    Id = id "zombie"
                                    Name = "Zombie"
                                    StatBlock = Some "zombie"
                                    Hp = { Current = 40; Max = 40; Temp = 0 } } ]

                  let arena = fighting [ member' cora 18; foe (id "zombie") 10 Close; foe wolfId 9 Close ] dead

                  Round.round
                      (fun _ -> Rng.fixedRolls [ 1; 1; 1; 1; 1; 1 ])
                      Set.empty
                      arena
                      [ act cora "Cora turns the undead" (feature "turn-undead" None)
                        act (id "zombie") "slams" (Attack(cora, None))
                        wolfBites cora ]

              let turned = turning level2
              Expect.contains turned.Rolls (Skipped(id "zombie", "incapacitated")) "it does nothing"
              Expect.isFalse ((who wolfId turned.World).Conditions.ContainsKey Frightened) "a wolf is alive"
              Expect.equal (who (id "zombie") turned.World).Hp.Current 40 "unhurt"

              Expect.equal
                  (CombatOrders.nearestFoes turned.World turned.World.Combat.Value)
                  [ wolfId; id "zombie" ]
                  "left alone"

              let hurt = hurt 3 (id "zombie") turned.World
              Expect.isTrue (Active.has Turned (who (id "zombie") hurt)) "a wound with no roll is not a hit"

              let struck =
                  Evolve.fold
                      turned.World
                      (Harm.woundsRolled
                          (Rng.fixedRolls [ 1 ])
                          turned.World
                          false
                          (who (id "zombie") turned.World)
                          [ 3, Slashing ]
                          "a blow")

              Expect.isTrue (Sheet.canAct (who (id "zombie") struck)) "a blow ends it"

              let seared = turning level5
              Expect.isLessThan (who (id "zombie") seared.World).Hp.Current 40 "burned"
              Expect.contains seared.Rolls (Skipped(id "zombie", "incapacitated")) "and turned all the same"
          }

          test "a monk's attack has one more bare blow, unless the Bonus Action is used (#610)" {
              let arena = fighting [ member' kai 18; foe wolfId 10 Close ] level2

              let blows orders =
                  Round.round
                      (fun _ -> Rng.fixedRolls [ 2; 2 ])
                      Set.empty
                      arena
                      (orders @ [ act wolfId "waits" (Dodge "waits") ])
                  |> _.Rolls
                  |> attacks
                  |> List.length

              let kick = act kai "Kai kicks the wolf" (Attack(wolfId, None))
              Expect.equal (blows [ kick ]) 2 "one and one"

              Expect.equal
                  (blows [ kick; act kai "on guard" (feature "patient-defense" None) ])
                  1
                  "the Bonus Action is used"

              let spent = act kai "her lore" (feature "second-wind" None)
              Expect.equal (blows [ kick; spent ]) 2 "a refused one takes nothing"
              Expect.equal (blows [ kick; act kai "a flurry" (feature "flurry-of-blows" None) ]) 3 "a flurry is two"
          }

          test "a monk's bare blow spares too (#546)" {
              let weak =
                  { level2 with
                      Characters =
                          level2.Characters.Change(
                              wolfId,
                              Option.map (fun wolf ->
                                  { wolf with
                                      Hp = { wolf.Hp with Current = 7 } })
                          ) }

              let arena = fighting [ member' kai 18; foe wolfId 10 Close ] weak
              let kick = act kai "Kai kicks the wolf" (Attack(wolfId, None))

              let left answers =
                  (Round.roundAnswered
                      answers
                      None
                      (fun _ -> Rng.fixedRolls [ 18; 3; 18; 3 ])
                      Set.empty
                      arena
                      [ kick; act wolfId "waits" (Dodge "waits") ])
                      .World.Characters[wolfId]

              Expect.equal (left RulingAnswers.none).Life Dead "the second blow kills"
              let spared = left (RulingAnswers.none.Add((kai, kick.Intent), SpareAnswer [ wolfId ]))
              Expect.equal (spared.Life, spared.Hp.Current) (Alive, 1) "or knocks out"
          }

          test "a blow that code aims leaves a turned foe alone, and the free blow needs a monk's weapon (#610)" {
              let boar =
                  { (who wolfId level5) with
                      Id = id "boar"
                      Name = "Boar"
                      Hp = { Current = 90; Max = 90; Temp = 0 } }

              let arena =
                  fighting
                      [ member' kai 18; foe wolfId 10 Close; foe (id "boar") 9 Close ]
                      (Evolve.fold level5 [ CharacterCreated boar ])

              let turned =
                  Evolve.fold
                      arena
                      [ FeatureStarted(id "boar", ClassFeatures.lasting arena Turned 1)
                        ItemCreated
                            { arena.Items[axe] with
                                Id = ItemId "kai-longsword"
                                Name = "Longsword"
                                Kind = Weapon "longsword"
                                Holder = HeldBy kai } ]

              let struck (current: World) actor weapon =
                  Round.round
                      (fun _ -> Rng.fixedRolls [ 19; 6; 19; 6; 19; 6 ])
                      Set.empty
                      current
                      [ act actor "strikes" (Attack(wolfId, weapon))
                        act wolfId "waits" (Dodge "waits")
                        act (id "boar") "waits" (Dodge "waits") ]
                  |> _.Rolls
                  |> attacks
                  |> List.map (fun (_, target, _, _) -> target)

              let weak =
                  Evolve.fold
                      turned
                      [ Damaged(
                            wolfId,
                            1,
                            Slashing,
                            "a cut",
                            { (who wolfId turned).Hp with
                                Current = 1 }
                        ) ]

              Expect.equal (struck weak kai None) [ wolfId ] "no other foe is free to strike"

              let sturdy =
                  Evolve.fold turned [ Damaged(wolfId, 1, Slashing, "a cut", { Current = 90; Max = 90; Temp = 0 }) ]

              Expect.equal (struck sturdy kai None).Length 3 "two blows and the free one"
              Expect.equal (struck sturdy kai (Some(ItemId "kai-longsword"))).Length 2 "no monk's weapon"
          }

          test "a save against Stunning Strike does not cut an opening short (#610)" {
              let arena = fighting [ member' kai 18; foe wolfId 10 Close ] level5

              let won =
                  { On = wolfId
                    Kind = EdgeKind.Open
                    By = una
                    EndsAfterRound = 5 }

              let outcome =
                  Round.round
                      (dice [ kai, [ 15; 15; 1; 19; 15; 15; 1; 15; 15; 1 ]; wolfId, [ 1 ] ])
                      Set.empty
                      (Evolve.fold arena [ EdgeWon won ])
                      [ act kai "Kai strikes to stun" (feature "stunning-strike" (Some wolfId))
                        act kai "Kai kicks the wolf" (Attack(wolfId, None))
                        act wolfId "waits" (Dodge "waits") ]

              Expect.equal (uses kai Features.Pools.focusPoints outcome.World) 4 "a point"
              Expect.isFalse (outcome.Events |> List.exists _.IsEdgeWon) "the longer one stands"
          }

          test "a feature of the blow given alone is a blow; the commands give both (#610)" {
              let arena = fighting [ member' kai 18; member' una 17; foe wolfId 10 Close ] level5
              let stun = act kai "Kai strikes to stun" (feature "stunning-strike" (Some wolfId))

              Expect.equal
                  (Mechanics.withBlow arena [ stun ] |> List.map _.Kind)
                  [ stun.Kind; Attack(wolfId, None) ]
                  "bare hands"

              let wild = act una "Una swings wildly" (feature "reckless-attack" (Some wolfId))

              Expect.equal
                  (Mechanics.withBlow arena [ wild ] |> List.map _.Kind)
                  [ wild.Kind; Attack(wolfId, Some axe) ]
                  "the weapon in hand"

              let kick = act kai "kicks" (Attack(wolfId, None))
              Expect.equal (Mechanics.withBlow arena [ stun; kick ]) [ stun; kick ] "as given"

              Expect.isOk (Commands.parse arena kai "/stun wolf") "/stun"
              Expect.isOk (Commands.parse arena una "/reckless wolf with greataxe") "/reckless"
              Expect.isError (Commands.parse arena una "/stun wolf") "no monk"

              Expect.equal
                  (Commands.parse party una "/power rage" |> Result.map (List.map _.Kind))
                  (Ok [ feature "rage" None ])
                  "/power"

              Expect.isError (Commands.parse party una "/power second wind") "not theirs"
              Expect.isError (Commands.parse level5 kai "/power patient defense") "there is no fight"

              Expect.equal
                  (refusals (run [] level5 [ stun ]).Rolls)
                  [ kai, "no Stunning Strike is used: there is no blow for it" ]
                  "told truly"
          }

          test "Innate Sorcery and Magical Cunning do what they say (#610)" {
              let caster key =
                  let hero =
                      { (who miraId party) with
                          Class = Some key
                          Level = 2
                          Resources =
                              Map.foldBack
                                  Map.add
                                  (Spellcasting.pools key 2)
                                  (ClassFeatures.pools key 2 (who miraId party).Abilities) }

                  { party with
                      Characters = party.Characters.Add(miraId, hero) }

              let innate = run [] (caster "sorcerer") [ act miraId "her magic" (feature "innate-sorcery" None) ]
              Expect.isTrue (Active.has InnateSorcery (who miraId innate.World)) "in effect"
              Expect.equal (uses miraId Features.Pools.innateSorcery innate.World) 1 "one of two"
              let again = run [] innate.World [ act miraId "her magic" (feature "innate-sorcery" None) ]
              Expect.equal (uses miraId Features.Pools.innateSorcery again.World) 1 "not while it lasts"

              let rite (world: World) = run [] world [ act miraId "the rite" (feature "magical-cunning" None) ]
              Expect.isNonEmpty (refusals (rite (caster "warlock")).Rolls) "nothing to bring back"
              let spent = Evolve.fold (caster "warlock") [ ResourceSet(miraId, Spellcasting.pactPool, 0) ]
              Expect.equal (uses miraId Spellcasting.pactPool (rite spent).World) 1 "half of two"
          }

          test "Patient Defense is a Dodge until the monk's next turn, across the page" {
              // The wolf acts before Kai, so this round's bite is before the Dodge and next round's is under it.
              let arena = fighting [ foe wolfId 18 Close; member' kai 10 ] level2
              let defend = act kai "Kai settles into a patient defense" (feature "patient-defense" None)

              let one = Round.round (dice [ kai, [ 9 ]; wolfId, [ 2; 2 ] ]) Set.empty arena [ defend; wolfBites kai ]

              Expect.isTrue (Active.has Dodging (who kai one.World)) "dodging after the turn"
              Expect.equal (uses kai Features.Pools.focusPoints one.World) 1 "a point spent"

              let advantageOf rolls =
                  rolls
                  |> List.choose (function
                      | Attacked(attacker, _, _, roll, _, _, _, _) when attacker = wolfId -> Some roll.Advantage
                      | _ -> None)

              Expect.equal (advantageOf one.Rolls) [ Normal ] "the first bite came before the Dodge"

              let next = Evolve.fold one.World (Round.endRound one.World)

              let two =
                  Round.round
                      (dice [ kai, [ 9 ]; wolfId, [ 2; 2 ] ])
                      (Combat.lastDodgers [ defend; wolfBites kai ])
                      next
                      [ wolfBites kai; act kai "Kai waits" (NoRoll "waits") ]

              Expect.equal (advantageOf two.Rolls) [ Disadvantage ] "the next bite is against a dodger"
              Expect.isFalse (Active.has Dodging (who kai two.World)) "it ends when Kai's turn begins"

              // With no Focus Point left it is refused, and nothing carries over.
              let spent = Evolve.fold arena [ ResourceSet(kai, Features.Pools.focusPoints, 0) ]

              let none = Round.round (dice [ kai, [ 9 ]; wolfId, [ 2; 2 ] ]) Set.empty spent [ defend; wolfBites kai ]

              Expect.equal (refusals none.Rolls |> List.map fst) [ kai ] "refused"
              Expect.isFalse (Active.has Dodging (who kai none.World)) "no Dodge"
          }

          test "a feature order that names a foe to strike is two actions, the feature first" {
              let order: Orders.Order =
                  { Actor = MemberId "una"
                    Intent = "Una flies into a rage and hews at the wolf"
                    Kind = Orders.OrderKind.UseFeature(FeatureId "rage", None, Some(TargetId "wolf"), Some axe) }

              Expect.equal
                  (Orders.toActions order |> List.map _.Kind)
                  [ feature "rage" None; Attack(wolfId, Some axe) ]
                  "the Rage, then the attack"

              let alone =
                  { order with
                      Kind = Orders.OrderKind.UseFeature(FeatureId "lay-on-hands", Some(FighterId "bram"), None, None) }

              Expect.equal
                  (Orders.toActions alone |> List.map _.Kind)
                  [ feature "lay-on-hands" (Some bramId) ]
                  "no attack named: one action"
          }

          test "a failed check in a round spends a held Bardic die" {
              let arena =
                  fighting [ member' miraId 18; foe wolfId 10 Close ] party
                  |> fun current ->
                      Evolve.fold
                          current
                          [ FeatureStarted(miraId, ClassFeatures.lasting current (Inspired(6, lyra)) 60) ]

              let outcome =
                  Round.round
                      (dice [ miraId, [ 10; 6 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      arena
                      [ act
                            miraId
                            "Mira vaults the rocks"
                            (Check("a hard vault", SkillCheck Athletics, Medium, Normal, None))
                        wolfBites miraId ]

              match outcome.Rolls |> List.head with
              | Checked(_, _, 15, roll, true) -> Expect.equal roll.Total 17 "10 + 1 + the die's 6"
              | other -> failtestf "expected the failure turned by the die, got %A" other

              Expect.isFalse (Active.has (Inspired(0, lyra)) (who miraId outcome.World)) "spent"
          } ]

// ---------- Sneak Attack on a hit ----------

let private sword =
    World.itemsHeldBy miraId party |> List.find (fun item -> item.Name = "Shortsword") |> _.Id

let private blade =
    World.itemsHeldBy bramId party |> List.find (fun item -> item.Name = "Longsword") |> _.Id

let private damages (events: Event list) =
    events
    |> List.choose (function
        | Damaged(who', amount, _, reason, _) -> Some(who', amount, reason)
        | _ -> None)

[<Tests>]
let sneakAttack =
    testList
        "Sneak Attack in play"
        [ test "a rogue's finesse hit with an able companion present adds the Sneak Attack dice to the hit" {
              // d20 15 hits; 1d6 (3) + Dexterity 3; Sneak Attack 1d6 (4).
              let outcome = run [ 15; 3; 4 ] party [ act miraId "Mira stabs the wolf" (Attack(wolfId, Some sword)) ]
              Expect.equal (attacks outcome.Rolls) [ miraId, wolfId, true, 10 ] "the roll shows the whole hit"

              Expect.equal
                  (damages outcome.Events)
                  [ wolfId, 10, "Mira's Shortsword, a Sneak Attack" ]
                  "one damage, named for the narrator"

              Expect.equal
                  (outcome.Events |> List.filter _.IsDamageRolled)
                  [ DamageRolled(
                        OfAttack(miraId, wolfId),
                        [ { Sides = 6
                            Faces = [ 3 ]
                            Modifier = 3
                            From = None }
                          { Sides = 6
                            Faces = [ 4 ]
                            Modifier = 0
                            From = Some "Sneak Attack" } ]
                    ) ]
                  "the weapon's die and the Sneak Attack's"

              Expect.equal
                  (Evolve.fold party (outcome.Events |> List.filter (_.IsDamageRolled >> not)))
                  (Evolve.fold party outcome.Events)
                  "and they change nothing"
          }

          test "a fighter's hit and a critical keep their dice" {
              let hit = run [ 15; 3 ] party [ act bramId "Bram cuts at the wolf" (Attack(wolfId, Some blade)) ]

              Expect.equal
                  (hit.Events |> List.filter _.IsDamageRolled)
                  [ DamageRolled(
                        OfAttack(bramId, wolfId),
                        [ { Sides = 8
                            Faces = [ 3 ]
                            Modifier = 3
                            From = None } ]
                    ) ]
                  "one d8"

              let critical =
                  run [ 20; 2; 5 ] party [ act bramId "Bram cuts at the wolf" (Attack(wolfId, Some blade)) ]

              Expect.equal
                  (critical.Events |> List.filter _.IsDamageRolled)
                  [ DamageRolled(
                        OfAttack(bramId, wolfId),
                        [ { Sides = 8
                            Faces = [ 2; 5 ]
                            Modifier = 3
                            From = None } ]
                    ) ]
                  "two d8 in the order drawn"

              let miss = run [ 2 ] party [ act bramId "Bram cuts at the wolf" (Attack(wolfId, Some blade)) ]
              Expect.isFalse (miss.Events |> List.exists _.IsDamageRolled) "a miss has none"
          }

          test "no Sneak Attack with Disadvantage, for another class, or unarmed" {
              let poisoned = Evolve.fold party [ ConditionAdded(miraId, Poisoned, None) ]
              // Two d20s (15 and 12, the 12 kept); the damage die; no third die is drawn for a Sneak Attack.
              let hindered =
                  run [ 15; 12; 3 ] poisoned [ act miraId "Mira stabs the wolf" (Attack(wolfId, Some sword)) ]

              Expect.equal (attacks hindered.Rolls) [ miraId, wolfId, true, 6 ] "the weapon's damage only"

              let fighter = run [ 15; 3; 6 ] party [ act bramId "Bram cuts at the wolf" (Attack(wolfId, Some blade)) ]
              // 1d8 (3) + Strength 3.
              Expect.equal (attacks fighter.Rolls) [ bramId, wolfId, true, 6 ] "a fighter has none"

              let fist = run [ 15; 6 ] party [ act miraId "Mira punches the wolf" (Attack(wolfId, None)) ]

              Expect.equal
                  (damages fist.Events |> List.map (fun (_, _, reason) -> reason))
                  [ "Mira's Unarmed Strike" ]
                  "no weapon"
          }

          test "outside a fight a page's second attack by the same rogue carries none (once per turn)" {
              let outcome =
                  run
                      [ 15; 1; 2; 15; 1; 6 ]
                      party
                      [ act miraId "Mira stabs the wolf" (Attack(wolfId, Some sword))
                        act miraId "Mira stabs the wolf again" (Attack(wolfId, Some sword)) ]

              // 1 + 3 + Sneak Attack 2, then 1 + 3 alone.
              Expect.equal
                  (attacks outcome.Rolls |> List.map (fun (_, _, _, damage) -> damage))
                  [ 6; 4 ]
                  "the first only"
          }

          test "nor when the first wound's reason goes on after the Sneak Attack (#346: a skeleton and a sling)" {
              let boned =
                  { party with
                      Items = party.Items.Change(sword, Option.map (fun item -> { item with Kind = Weapon "sling" }))
                      Characters =
                          party.Characters.Change(
                              wolfId,
                              Option.map (fun wolf ->
                                  { wolf with
                                      StatBlock = Some "skeleton"
                                      Hp = { wolf.Hp with Current = 40; Max = 40 } })
                          ) }

              // 1 + 3 + Sneak Attack 2, then 1 + 3 alone (the skeleton takes both twice).
              let outcome =
                  run
                      [ 15; 1; 2; 15; 1; 6 ]
                      boned
                      [ act miraId "Mira stones the wolf" (Attack(wolfId, Some sword))
                        act miraId "Mira stones the wolf again" (Attack(wolfId, Some sword)) ]

              Expect.equal
                  (attacks outcome.Rolls |> List.map (fun (_, _, _, damage) -> damage))
                  [ 12; 8 ]
                  "the first only"
          }

          test "in a round the rogue who moves in beside a companion gets it; alone in the fight she does not" {
              let together = fighting [ member' miraId 18; member' bramId 12; foe wolfId 10 Near ] party
              let stab = act miraId "Mira stabs the wolf" (Attack(wolfId, Some sword))

              let outcome =
                  Round.round
                      (dice [ miraId, [ 15; 3; 4 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      together
                      [ stab; wolfBites miraId ]

              Expect.equal (attacks outcome.Rolls |> List.head) (miraId, wolfId, true, 10) "with Bram in the fight"

              let alone = fighting [ member' miraId 18; foe wolfId 10 Near ] party

              let single =
                  Round.round
                      (dice [ miraId, [ 15; 3; 4 ]; wolfId, [ 2; 2 ] ])
                      Set.empty
                      alone
                      [ stab; wolfBites miraId ]

              Expect.equal (attacks single.Rolls |> List.head) (miraId, wolfId, true, 6) "no ally beside the wolf"
          }

          test "no power is spent for nothing: Second Wind for one who is not hurt, a verse for a foe" {
              let spends actor intent key target pool current =
                  let after = (run [ 5 ] current [ act actor intent (feature key target) ]).World
                  uses actor pool current - uses actor pool after

              let wind = spends bramId "Bram uses Second Wind" "second-wind" None "second-wind"
              Expect.equal (wind party) 0 "not hurt"
              Expect.equal (wind (hurt 3 bramId party)) 1 "hurt"

              let verse on = spends lyra "Lyra inspires them" "bardic-inspiration" (Some on) "bardic-inspiration" party

              Expect.equal (verse wolfId) 0 "a foe"
              Expect.equal (verse miraId) 1 "a friend"
          }

          test "a page with a Sneak Attack keeps the round invariant: the replayed hit is the whole hit" {
              let together = fighting [ member' miraId 18; member' bramId 12; foe wolfId 10 Close ] party
              let stab = act miraId "Mira stabs the wolf" (Attack(wolfId, Some sword))
              // A Critical Hit: the weapon's die and the Sneak Attack's die are both doubled (3 + 3 + 3, then 4 + 4).
              let outcome =
                  Round.round (dice [ miraId, [ 20; 3; 3; 4; 4 ]; wolfId, [ 2; 2 ] ]) Set.empty together [ stab ]

              Expect.equal (attacks outcome.Rolls |> List.head) (miraId, wolfId, true, 17) "doubled dice"
              Expect.equal (who wolfId outcome.World).Life Dead "the wolf is dead"

              Expect.isFalse
                  (outcome.Rolls
                   |> List.exists (function
                       | Attacked(attacker, _, _, _, _, _, _, _) -> attacker = wolfId
                       | _ -> false))
                  "and takes no turn"
          } ]
