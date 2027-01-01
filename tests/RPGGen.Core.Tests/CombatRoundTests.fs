/// Initiative and the pure round runner (#96, docs/combat-rounds.md §4-§8).
module RPGGen.Core.Tests.CombatRoundTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private greyId = CharacterId "grey-wolf"
let private scoutId = CharacterId "scout"
let private tamId = CharacterId "old-tam"

/// The fixture plus a second wolf and a scout (longbow), every foe Hostile.
let private arena =
    let built, _ = apply world [ npc "Grey Wolf" (Some "wolf"); npc "Scout" (Some "scout") ]

    Evolve.fold
        built
        [ AttitudeChanged(wolfId, Hostile)
          AttitudeChanged(greyId, Hostile)
          AttitudeChanged(scoutId, Hostile) ]

let private update id (change: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

let private withHp id hp =
    update id (fun character ->
        { character with
            Hp = { character.Hp with Current = hp } })

let private weaponOf id (current: World) =
    World.itemsHeldBy id current |> List.tryFind (fun item -> item.Kind.IsWeapon) |> Option.map _.Id

let private longbow =
    World.itemsHeldBy scoutId arena |> List.find (fun item -> item.Kind = Weapon "longbow") |> _.Id

let private party id initiative =
    { Id = id
      Side = PartySide
      Initiative = initiative
      Zone = None }

let private foe id initiative zone =
    { Id = id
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

let private combatOf (current: World) =
    current.Combat |> Option.defaultWith (fun () -> failtest "a fight is in progress")

/// Fixed dice per combatant; drawing for anyone else fails the test.
let private dice (rolls: (CharacterId * int list) list) =
    let streams = rolls |> List.map (fun (id, values) -> id, Rng.fixedRolls values) |> Map.ofList

    fun id -> streams.TryFind id |> Option.defaultWith (fun () -> failtestf "no dice for %A" id)

let private order actor kind : PlannedAction =
    { Actor = actor
      Intent = "fights"
      Kind = kind }

/// A round with no Dodge carried over from the last one.
let private freshRound streamOf (current: World) orders = Round.round streamOf Set.empty current orders

let private attack actor target weapon = order actor (Attack(target, weapon))
let private dodge actor = order actor (Dodge "on guard")

let private actorOf roll =
    match roll with
    | Checked(actor, _, _, _, _)
    | Contested(actor, _, _, _, _)
    | Attacked(actor, _, _, _, _, _, _, _)
    | Unrolled actor
    | Helped(actor, _, _)
    | Refused(actor, _)
    | DeathSave(actor, _, _)
    | Skipped(actor, _)
    | Closed(actor, _, _) -> Some actor
    | Initiative _ -> None

let private d20Of roll =
    match roll with
    | Attacked(_, _, _, d20, _, _, _, _) -> d20
    | other -> failtestf "not an attack: %A" other

// ---------- initiative ----------

/// Fixed initiative dice per roll group key.
let private groupDice (rolls: (string * int list) list) =
    let streams =
        rolls
        |> List.map (fun (group, values) -> Initiative.initiativeKey group, Rng.fixedRolls values)
        |> Map.ofList

    fun key -> streams.TryFind key |> Option.defaultWith (fun () -> failtestf "no dice for %s" key)

let private entrant id side zone : Entrant = { Id = id; Side = side; Zone = zone }

let private everyone =
    [ entrant miraId PartySide None
      entrant bramId PartySide None
      entrant wolfId FoeSide (Some Near)
      entrant greyId FoeSide (Some Near)
      entrant scoutId FoeSide (Some Far) ]

/// Bram with Dexterity 15, level with the wolves (the party-before-foes tie).
let private nimbleBram =
    arena
    |> update bramId (fun bram ->
        { bram with
            Abilities = { bram.Abilities with Dex = 15 } })

let private tiedDice () =
    groupDice
        [ "id:mira", [ 10; 4 ] // +3: 13 (with Disadvantage, 4: 7)
          "id:bram", [ 11; 3 ] // +2 with Dexterity 15: 13
          "block:wolf", [ 11 ] // +2: 13
          "block:scout", [ 11 ] ] // +2: 13

let private genSeed = Gen.choose (0, System.Int32.MaxValue) |> Gen.map uint64

let private genEntrants =
    gen {
        let! picked = Gen.subListOf everyone
        let! ghost = Gen.elements [ true; false ]
        // Someone who does not exist is left out.
        return if ghost then (entrant (CharacterId "ghost") FoeSide (Some Near)) :: picked else picked
    }

let private property name (generator: Gen<'a>) (check: 'a -> unit) =
    testPropertyWithConfig
        { FsCheckConfig.defaultConfig with
            maxTest = 200 }
        name
        (Prop.forAll (Arb.fromGen generator) check)

let private totalsBy (order: Combatant list) =
    order |> List.map (fun combatant -> combatant.Id, combatant.Initiative) |> Map.ofList

let private initiativeTests =
    testList
        "initiative"
        [ test "ties go to the higher Dexterity, then the party, then the id; one roll for foes of one stat block" {
              let order, rolls = Initiative.rollInitiative (tiedDice ()) nimbleBram false everyone

              Expect.equal
                  (order |> List.map _.Id)
                  [ miraId; bramId; greyId; wolfId; scoutId ]
                  "13 each: Dex 16, 15 (party), 15, 15, 14"

              Expect.isTrue (order |> List.forall (fun combatant -> combatant.Initiative = 13)) "every total is 13"

              Expect.equal
                  (rolls
                   |> List.map (function
                       | Initiative(who, _, _) -> who
                       | other -> failtestf "%A" other))
                  [ [ miraId ]; [ bramId ]; [ greyId; wolfId ]; [ scoutId ] ]
                  "the wolves share one roll; the rolls come highest first"

              Expect.equal
                  (order |> List.find (fun combatant -> combatant.Id = scoutId)).Zone
                  (Some Far)
                  "zones carried over"
          }

          test "a surprised party rolls with Disadvantage; the foes do not" {
              let order, rolls = Initiative.rollInitiative (tiedDice ()) nimbleBram true everyone
              let totals = totalsBy order
              Expect.equal totals[miraId] 7 "Mira keeps the 4"
              Expect.equal totals[bramId] 5 "Bram keeps the 3"
              Expect.equal totals[wolfId] 13 "the wolves are not surprised"
              Expect.equal (order |> List.map _.Id) [ greyId; wolfId; scoutId; miraId; bramId ] "highest first"

              match rolls |> List.last with
              | Initiative(_, roll, _) ->
                  Expect.equal roll.Faces [ 11; 3 ] "two dice"
                  Expect.equal roll.Advantage Disadvantage "with Disadvantage"
              | other -> failtestf "%A" other
          }

          test "a fight starts with the present, living party (the downed too) and the foes at their zones" {
              let downed = Evolve.fold arena (Harm.damage (bram' arena) 12 Slashing "a fall")
              let began, rolls = Initiative.start 7UL 3 downed false [ wolfId, Near; greyId, Near ]

              match began with
              | FightBegan combat ->
                  Expect.equal combat.Round 1 "round 1"
                  Expect.equal combat.StartedOnPage 3 "this page"

                  Expect.equal
                      (combat.Order |> List.map _.Id |> Set.ofList)
                      (Set [ miraId; bramId; wolfId; greyId ])
                      "everyone"

                  Expect.equal rolls.Length 3 "Mira, Bram and the wolves"
              | other -> failtestf "%A" other

              let dead = Evolve.fold arena [ LifeChanged(bramId, Dead) ]

              match fst (Initiative.start 7UL 3 dead false [ wolfId, Near ]) with
              | FightBegan combat ->
                  Expect.isFalse (combat.Order |> List.exists (fun one -> one.Id = bramId)) "the dead do not fight"
              | other -> failtestf "%A" other
          }

          test "a newcomer joins with its own roll, after its equals; only once" {
              let running = arena |> fighting [ party miraId 30; foe wolfId 1 Near ]

              match Initiative.join 7UL 4 running (combatOf running) (entrant scoutId FoeSide (Some Far)) with
              | Some(CombatantJoined joiner, Initiative([ who ], _, total)) ->
                  Expect.equal who scoutId "the scout's roll"
                  Expect.equal joiner.Initiative total "the total is kept"
                  let joined = Evolve.fold running [ CombatantJoined joiner ]

                  Expect.equal
                      ((combatOf joined).Order |> List.map _.Id)
                      [ miraId; scoutId; wolfId ]
                      "placed by its total"
              | other -> failtestf "%A" other

              Expect.isNone
                  (Initiative.join 7UL 4 running (combatOf running) (entrant wolfId FoeSide (Some Near)))
                  "already fighting"
          }

          property "the order is the existing entrants, each once, highest first" (Gen.zip genSeed genEntrants)
          <| fun (seed, entrants) ->
              let order, rolls = Initiative.rollInitiative (Rng.forKey seed 3) arena false entrants
              let expected = entrants |> List.map _.Id |> List.filter arena.Characters.ContainsKey |> Set.ofList
              Expect.equal (order |> List.map _.Id |> Set.ofList) expected "the existing entrants"
              Expect.equal order.Length expected.Count "each once"
              Expect.equal order (Initiative.sortOrder arena order) "sorted"

              Expect.isTrue
                  (order |> List.pairwise |> List.forall (fun (ahead, behind) -> ahead.Initiative >= behind.Initiative))
                  "highest first"

              Expect.equal
                  (rolls
                   |> List.sumBy (function
                       | Initiative(who, _, _) -> who.Length
                       | _ -> 0))
                  order.Length
                  "every combatant has one roll"

          property "a newcomer, or the party's surprise, changes no one else's roll" genSeed
          <| fun seed ->
              let rngFor = Rng.forKey seed 3

              let totals entrants surprised =
                  Initiative.rollInitiative rngFor arena surprised entrants |> fst |> totalsBy

              let plain = totals everyone false
              let withTam = totals (entrant tamId FoeSide (Some Near) :: everyone) false
              let surprised = totals everyone true

              for KeyValue(id, total) in plain do
                  Expect.equal withTam[id] total $"{id}: unchanged by Old Tam"

              for id in [ wolfId; greyId; scoutId ] do
                  Expect.equal surprised[id] plain[id] $"{id}: unchanged by the party's surprise" ]

// ---------- defaults ----------

let private defaultTests =
    testList
        "default orders"
        [ test
              "a member repeats last round's attack on a standing foe, else dodges; the foes spread their attacks (#118)" {
              let current =
                  arena
                  |> withHp miraId 4
                  |> fighting [ party miraId 20; party bramId 15; foe wolfId 10 Close; foe greyId 5 Close ]

              let shortsword = weaponOf miraId current

              let lastRound: PlannedAction list =
                  [ { Actor = miraId
                      Intent = "Mira stabs the wolf"
                      Kind = Attack(wolfId, shortsword) } ]

              let orders, defaulted = CombatOrders.withDefaults current (combatOf current) lastRound []
              Expect.equal defaulted [ miraId; bramId; wolfId; greyId ] "everyone, in initiative order"

              Expect.equal
                  (orders |> List.map _.Kind)
                  [ Attack(wolfId, shortsword); Dodge "no order given"; Attack(miraId, None); Attack(bramId, None) ]
                  "Mira again, Bram dodges; the wolf goes for Mira, who hit it; the grey wolf for Bram"
          }

          test
              "after a kick, a hero whom the words leave out goes on with the weapon in hand, a Monk and a brawl with the fists (#558, #613)" {
              let kick: PlannedAction =
                  { Actor = miraId
                    Intent = "Mira kicks the wolf"
                    Kind = Attack(wolfId, None) }

              let by who kind : PlannedAction =
                  { Actor = who
                    Intent = "an act"
                    Kind = kind }

              let after rounds (current: World) =
                  let current = current |> fighting [ party miraId 20; foe wolfId 10 Close ]
                  let lastRound = CombatOrders.toRepeat current rounds []
                  let orders, _ = CombatOrders.withDefaults current (combatOf current) lastRound []
                  orders |> List.find (fun order -> order.Actor = miraId) |> _.Kind

              let next = after [ [ by bramId (Attack(wolfId, weaponOf bramId arena)) ]; [ kick ] ]

              Expect.equal (next arena) (Attack(wolfId, weaponOf miraId arena)) "her shortsword"

              let drawn = by bramId (Attack(wolfId, weaponOf bramId arena))

              Expect.equal
                  (CombatOrders.toRepeat arena [ [ kick ] ] [ drawn ] |> List.map _.Kind)
                  [ Attack(wolfId, weaponOf miraId arena) ]
                  "Bram draws steel in this very round"

              let monk = arena |> update miraId (fun mira -> { mira with Class = Some "monk" })
              Expect.equal (next monk) (Attack(wolfId, None)) "a Monk"

              let bare = (weaponOf miraId arena).Value
              let bare = Evolve.evolve arena (ItemDestroyed(bare, "broken"))
              Expect.equal (next bare) (Attack(wolfId, None)) "nothing in hand"

              let fists = Attack(wolfId, None)
              let foes = by wolfId (Attack(miraId, weaponOf bramId arena))
              Expect.equal (arena |> after [ [ foes; by bramId fists ]; [ kick ] ]) fists "no hero has drawn steel"

              Expect.equal
                  (arena |> after [ [ kick; by bramId (Cast(SpellId "fire-bolt", [ wolfId ])) ] ])
                  (Attack(wolfId, weaponOf miraId arena))
                  "a harmful spell"
          }

          test "who is left out: able heroes with no order, in the party's order; a refused order is an order (#297)" {
              let current =
                  arena |> fighting [ party bramId 20; party miraId 15; foe wolfId 10 Close; foe greyId 5 Close ]

              let combat = combatOf current
              let leftOut = CombatOrders.leftOut current combat
              Expect.equal (leftOut []) [ miraId; bramId ] "nobody has an order"
              Expect.equal (leftOut [ dodge miraId; dodge wolfId ]) [ bramId ] "Bram has none"

              Expect.isEmpty
                  (leftOut
                      [ dodge miraId
                        { dodge bramId with
                            Kind = Impossible "too far" } ])
                  "refused, but given"

              let bramDown = current |> update bramId (fun character -> { character with Life = Down })

              Expect.equal (CombatOrders.leftOut bramDown combat []) [ miraId ] "Bram is down"
              Expect.equal (CombatOrders.question current [ bramId ]) "What does Bram do?" "one"
              Expect.equal (CombatOrders.question current [ miraId; bramId ]) "What do Mira and Bram do?" "two"

              let reaches who name =
                  { dodge who with
                      Kind = Impossible $"{name} has no holy water left" }

              let without orders = CombatOrders.withNoneLeft current orders
              let mira = reaches miraId "Mira"

              Expect.equal
                  (without [ mira; dodge bramId ] |> CombatOrders.noneLeftQuestion current)
                  "Mira has no holy water left. What does Mira do?"
                  "told before the round"

              Expect.isEmpty (without [ mira; dodge miraId; dodge bramId ]) "another order to play"

              Expect.isEmpty
                  (without
                      [ { mira with
                            Kind = Impossible "only magic could do that" } ])
                  "another refusal"
          }

          test "a given order stands; the fallen, the dead target and the downed get no repeat" {
              let current =
                  Evolve.fold arena [ LifeChanged(wolfId, Dead) ]
                  |> fun dead -> Evolve.fold dead (Harm.damage (bram' dead) 12 Slashing "a fall")
                  |> fighting [ party miraId 20; party bramId 15; foe wolfId 10 Close; foe greyId 5 Close ]

              let lastRound: PlannedAction list =
                  [ { Actor = miraId
                      Intent = "Mira stabs the wolf"
                      Kind = Attack(wolfId, None) } ]

              let given = dodge greyId
              let orders, defaulted = CombatOrders.withDefaults current (combatOf current) lastRound [ given ]
              Expect.equal defaulted [ miraId ] "Bram is down, the wolf dead, the grey wolf has its order"

              Expect.equal
                  orders
                  [ given
                    { Actor = miraId
                      Intent = "Mira keeps on guard"
                      Kind = Dodge "no order given" } ]
                  "the wolf is dead: dodge"
          }

          test "spread attacks (#118): no member draws a second foe while another has none; given orders count" {
              let current =
                  arena
                  |> withHp miraId 4
                  |> fighting
                      [ party miraId 20; party bramId 15; foe wolfId 10 Close; foe greyId 8 Close; foe scoutId 5 Far ]

              let targetsOf (orders: PlannedAction list) =
                  orders
                  |> List.filter (fun order -> order.Actor <> miraId && order.Actor <> bramId)
                  |> List.choose (fun order ->
                      match order.Kind with
                      | Attack(target, _) -> Some target
                      | _ -> None)
                  |> List.countBy id
                  |> Map.ofList

              let orders, _ = CombatOrders.withDefaults current (combatOf current) [] []
              let counts = targetsOf orders
              Expect.equal (counts.Values |> Seq.sort |> List.ofSeq) [ 1; 2 ] "three foes on two members: 2 and 1"
              Expect.equal counts[miraId] 2 "the weaker takes the extra foe"

              let given, _ =
                  CombatOrders.withDefaults
                      current
                      (combatOf current)
                      []
                      [ attack wolfId miraId None; attack greyId miraId None ]

              let givenCounts = targetsOf given
              Expect.equal givenCounts[bramId] 1 "the scout goes for Bram, whom nobody attacks"
          }

          test "a foe goes for the member who attacked it last round (the nearest threat)" {
              let current =
                  arena |> withHp miraId 4 |> fighting [ party miraId 20; party bramId 15; foe wolfId 10 Close ]

              let orders, _ =
                  CombatOrders.withDefaults current (combatOf current) [ attack bramId wolfId None ] [ dodge miraId ]

              Expect.contains
                  orders
                  { attack wolfId bramId None with
                      Intent = "Wolf attacks Bram" }
                  "Bram hit it"
          }

          property
              "the foes' default targets never differ by more than one between standing members"
              (Gen.choose (0, 5))
              (fun hp ->
                  let current =
                      arena
                      |> withHp miraId (hp + 1)
                      |> fighting
                          [ party miraId 20
                            party bramId 15
                            foe wolfId 10 Close
                            foe greyId 8 Close
                            foe scoutId 5 Far ]

                  let orders, _ =
                      CombatOrders.withDefaults current (combatOf current) [] [ dodge miraId; dodge bramId ]

                  let counts =
                      orders
                      |> List.choose (fun order ->
                          match order.Kind with
                          | Attack(target, _) -> Some target
                          | _ -> None)
                      |> List.countBy id
                      |> List.map snd

                  Expect.equal counts.Length 2 "both members are attacked"
                  Expect.isLessThanOrEqual (List.max counts - List.min counts) 1 "spread")

          test "ties on HP go to the earlier in the order; nobody standing: none" {
              let current =
                  arena
                  |> withHp miraId 5
                  |> withHp bramId 5
                  |> fighting [ foe wolfId 20 Close; party bramId 15; party miraId 10 ]

              Expect.equal (CombatOrders.foeTarget current (combatOf current)) (Some bramId) "Bram acts first"

              let fallen = Evolve.fold current [ LifeChanged(miraId, Down); LifeChanged(bramId, Down) ]
              Expect.isNone (CombatOrders.foeTarget fallen (combatOf fallen)) "nobody stands"
          } ]

// ---------- the round ----------

let private roundTests =
    testList
        "round"
        [ test "a member downed earlier in the round makes a death save on its turn, not its order (#26)" {
              let current = arena |> withHp bramId 3 |> fighting [ foe wolfId 20 Close; party bramId 10 ]
              // Bite +4: 15 hits AC 18, and at least 3 damage downs Bram at 3 HP.
              let outcome =
                  freshRound
                      (dice [ wolfId, [ 15; 1; 1 ]; bramId, [ 12 ] ])
                      current
                      [ attack wolfId bramId None; attack bramId wolfId (weaponOf bramId current) ]

              match outcome.Rolls with
              | [ Attacked(attacker, target, _, _, _, true, _, _); DeathSave(saver, roll, tally) ] ->
                  Expect.equal
                      (attacker, target, saver)
                      (wolfId, bramId, bramId)
                      "the wolf downs Bram, whose turn is a death save"

                  Expect.equal roll.Kept 12 "from Bram's own stream"
                  Expect.equal tally { Successes = 1; Failures = 0 } "a success"
              | other -> failtestf "%A" other

              Expect.equal (bram' outcome.World).Life Down "Bram is down"
              Expect.equal (bram' outcome.World).DeathSaves (Some { Successes = 1; Failures = 0 }) "the tally kept"
          }

          test "an order for a member down as the round began is refused after their death save (#115)" {
              let current =
                  arena
                  |> withHp miraId 0
                  |> update miraId (fun mira -> { mira with Life = Down })
                  |> fighting [ foe wolfId 20 Close; party bramId 15; party miraId 10 ]

              // A first round comes from the exploration Interpreter, which can give a downed member an order.
              let orders = [ dodge bramId; attack miraId wolfId None ]

              let outcome = freshRound (dice [ wolfId, [ 1; 1 ]; bramId, []; miraId, [ 12 ] ]) current orders

              match outcome.Rolls |> List.filter (fun roll -> actorOf roll = Some miraId) with
              | [ DeathSave(_, roll, _); Refused(_, reason) ] ->
                  Expect.equal roll.Kept 12 "the turn is still the death save, from Mira's stream"
                  Expect.equal reason (Mechanics.fallenReason (mira' current)) "the refusal says why"
              | other -> failtestf "%A" other

              Expect.equal (mira' outcome.World).Life Down "Mira stays down"
          }

          test "a foe killed before its turn takes none; a member whose target fell attacks another" {
              let current =
                  arena
                  |> withHp wolfId 1
                  |> fighting [ party miraId 20; foe wolfId 15 Close; party bramId 10; foe greyId 5 Close ]

              let outcome =
                  freshRound
                      (dice [ miraId, [ 15; 3 ]; wolfId, []; bramId, [ 15; 5 ]; greyId, [ 2 ] ])
                      current
                      [ attack miraId wolfId (weaponOf miraId current)
                        attack wolfId miraId None
                        attack bramId wolfId (weaponOf bramId current)
                        attack greyId miraId None ]

              match outcome.Rolls with
              | [ Attacked(_, killed, _, _, _, true, _, _)
                  Skipped(dead, "dead")
                  Attacked(_, retargeted, _, _, _, true, _, _)
                  Attacked(_, _, _, _, _, false, _, _) ] ->
                  Expect.equal killed wolfId "Mira kills the wolf"
                  Expect.equal dead wolfId "the dead wolf's turn is lost"
                  Expect.equal retargeted greyId "Bram turns on the grey wolf"
              | other -> failtestf "%A" other

              Expect.equal outcome.Fallbacks [ bramId ] "Bram's target was changed"
          }

          test "a Dodge starts on the dodger's turn and lasts until the start of its next (SRD 5.2.1, #123)" {
              let current = arena |> fighting [ foe wolfId 20 Close; party bramId 10; foe greyId 5 Close ]
              let orders = [ attack wolfId bramId None; dodge bramId; attack greyId bramId None ]
              let rolls = dice [ wolfId, [ 15; 3 ]; greyId, [ 15; 3 ]; bramId, [] ]

              let advantages (outcome: RoundOutcome) =
                  outcome.Rolls
                  |> List.choose (function
                      | Attacked(attacker, _, _, roll, _, _, _, _) -> Some(attacker, roll.Advantage)
                      | _ -> None)

              Expect.equal
                  (advantages (Round.round rolls Set.empty current orders))
                  [ wolfId, Normal; greyId, Disadvantage ]
                  "a new Dodge: the wolf strikes before it, the grey wolf after"

              Expect.equal
                  (advantages (Round.round rolls (set [ bramId ]) current orders))
                  [ wolfId, Disadvantage; greyId, Disadvantage ]
                  "last round's Dodge still covers Bram until his turn, and the new one after it"

              let noNewDodge = [ attack wolfId bramId None; order bramId (NoRoll "looks"); attack greyId bramId None ]

              Expect.equal
                  (advantages (Round.round rolls (set [ bramId ]) current noNewDodge))
                  [ wolfId, Disadvantage; greyId, Normal ]
                  "last round's Dodge ends at the start of Bram's turn"

              let stunned = Evolve.fold current [ ConditionAdded(bramId, Stunned, None) ]

              Expect.equal
                  (advantages (
                      Round.round
                          (dice [ wolfId, [ 15; 3 ]; greyId, [ 15; 3 ]; bramId, [ 10 ] ])
                          (set [ bramId ])
                          stunned
                          orders
                   )
                   |> List.head)
                  (wolfId, Advantage)
                  "a Stunned dodger has no Dodge (and is easier to hit)"

              Expect.equal
                  (Combat.lastDodgers
                      [ dodge bramId; attack wolfId bramId None; attack miraId wolfId None; dodge miraId ])
                  (set [ bramId ])
                  "last round's dodgers come from its played orders (Mira's second order was refused)"
          }

          test "melee moves in from Near; from Far the turn is spent closing" {
              let shortsword = weaponOf miraId arena
              let near = arena |> fighting [ party miraId 20; foe wolfId 10 Near ]

              let closing =
                  freshRound
                      (dice [ miraId, [ 15; 3 ]; wolfId, [ 2 ] ])
                      near
                      [ attack miraId wolfId shortsword; attack wolfId miraId None ]

              Expect.equal closing.Events.Head (ZoneChanged(wolfId, Close)) "the wolf is Close before the blow"
              Expect.isTrue (closing.Rolls.Head.IsAttacked) "and Mira strikes"

              let far = arena |> fighting [ party miraId 20; foe wolfId 10 Far ]
              // The wolf, now Near, closes and bites in its own turn.
              let spent =
                  freshRound
                      (dice [ miraId, []; wolfId, [ 2 ] ])
                      far
                      [ attack miraId wolfId shortsword; attack wolfId miraId None ]

              match spent.Rolls with
              | [ Closed(who, toward, Near); Attacked(_, _, _, _, _, false, _, _) ] ->
                  Expect.equal (who, toward) (miraId, wolfId) "spent closing"
              | other -> failtestf "%A" other

              Expect.equal spent.Events [ ZoneChanged(wolfId, Near); ZoneChanged(wolfId, Close) ] "Near, then Close"
          }

          test "a ranged attack has Disadvantage at Far and with an enemy Close, not at Near" {
              let shot zone =
                  let current = arena |> fighting [ foe scoutId 20 zone; party miraId 10 ]

                  let outcome =
                      freshRound
                          (dice [ scoutId, [ 15; 3; 4 ]; miraId, [] ])
                          current
                          [ attack scoutId miraId (Some longbow); order miraId (NoRoll "waits") ]

                  (d20Of outcome.Rolls.Head).Advantage

              Expect.equal (shot Far) Disadvantage "long range"
              Expect.equal (shot Close) Disadvantage "in close combat"
              Expect.equal (shot Near) Normal "normal range"
          }

          test "foes strike only the other side; the party never strikes its own" {
              let current =
                  arena
                  |> withHp bramId 5
                  |> fighting [ foe wolfId 20 Close; party miraId 15; party bramId 10; foe greyId 5 Close ]

              let outcome =
                  freshRound
                      (dice [ wolfId, [ 2 ]; miraId, []; bramId, []; greyId, [ 2 ] ])
                      current
                      [ attack wolfId greyId None; attack miraId bramId None; dodge bramId; attack greyId tamId None ]

              match outcome.Rolls with
              | [ Attacked(_, wolfTarget, _, _, _, _, _, _)
                  Refused(_, companion)
                  Unrolled _
                  Attacked(_, greyTarget, _, _, _, _, _, _) ] ->
                  Expect.equal (wolfTarget, greyTarget) (bramId, bramId) "both wolves turn on Bram (5 HP)"
                  Expect.stringContains companion "a companion" "Mira will not attack Bram"
              | other -> failtestf "%A" other

              Expect.equal outcome.Fallbacks [ wolfId; greyId ] "both foe orders were changed"
          }

          test "in a round too, a refused blow never names somebody whom the order leaves out" {
              let current = arena |> fighting [ party miraId 20; foe wolfId 10 Close ]

              for current in [ current; Evolve.fold current [ LifeChanged(tamId, Dead) ] ] do
                  let blow =
                      { attack miraId tamId None with
                          Intent = "Mira hacks at the roots" }

                  match
                      (freshRound (dice [ miraId, []; wolfId, [ 2 ] ]) current [ blow; attack wolfId miraId None ])
                          .Rolls
                  with
                  | Refused(_, reason) :: _ ->
                      Expect.equal
                          reason
                          "no attack is made: nobody here is its target (Mira hacks at the roots)"
                          "Old Tam"
                  | other -> failtestf "%A" other
          }

          test "one action per round; orders from outside the fight are refused; no rest in a fight" {
              let current = arena |> fighting [ party miraId 20; foe wolfId 10 Close ]

              let outcome =
                  freshRound
                      (dice [ miraId, []; wolfId, [ 2 ] ])
                      current
                      [ order miraId (TakeRest ShortRest)
                        dodge miraId
                        order tamId (NoRoll "watches")
                        attack wolfId miraId None ]

              match outcome.Rolls with
              | [ Refused(_, rest); Refused(_, again); Attacked _; Refused(outsider, outside) ] ->
                  Expect.equal rest "there is no resting in a fight" "no rest"
                  Expect.equal again "one action per round" "the second order"
                  Expect.equal (outsider, outside) (tamId, "not in the fight") "Old Tam is not fighting"
              | other -> failtestf "%A" other

              Expect.equal (Round.endRound outcome.World) [ RoundBegan 2 ] "the next page plays round 2"
          }

          test "a lone flee or yield is refused (the party acts together); outside a fight both are refused" {
              let current = arena |> fighting [ party miraId 20; party bramId 15 ]
              let cave = LocationId "ledge-cave"

              let outcome =
                  freshRound
                      (dice [ miraId, []; bramId, [] ])
                      current
                      [ order miraId (Flee cave); order bramId (Yield "enough") ]

              Expect.equal
                  outcome.Rolls
                  [ Refused(miraId, "the party leaves together, by one way out")
                    Refused(bramId, "the party yields together") ]
                  "a lone flee and a lone yield refused"

              Expect.isEmpty outcome.Events "nothing happens yet"

              let calm =
                  Mechanics.run
                      (Rng.fixedRolls [])
                      arena
                      [ order miraId (Dodge "ducks"); order bramId (Flee cave); order miraId (Yield "no") ]

              Expect.equal
                  calm.Rolls
                  [ Refused(miraId, "there is no fight")
                    Refused(bramId, "there is no fight")
                    Refused(miraId, "there is no fight") ]
                  "fight orders mean nothing outside a fight"
          }

          test "a typed /flee or /yield takes both heroes out of the fight (#304)" {
              let current = arena |> fighting [ party miraId 20; party bramId 15 ]
              let exit = (Commands.exits current).Head

              for line in [ $"/flee {exit.Label}"; "/yield" ] do
                  let orders =
                      match Commands.ofInput current line with
                      | Some(Ok orders) -> orders
                      | other -> failtestf "%s: %A" line other

                  let outcome = freshRound (dice [ miraId, []; bramId, [] ]) current orders
                  Expect.equal outcome.Rolls [ Unrolled miraId; Unrolled bramId ] $"{line}: neither is refused"
          }

          test "who may give and take orders: the standing who can act, the other side's standing, every foe line once" {
              let current =
                  arena
                  |> fighting
                      [ party miraId 20; foe wolfId 15 Close; party bramId 10; foe greyId 8 Near; foe scoutId 5 Far ]
                  |> update bramId (fun character -> { character with Life = Down })
                  |> update greyId (fun character ->
                      { character with
                          Conditions = character.Conditions.Add(Stunned, None) })

              let combat = combatOf current
              Expect.equal (CombatOrders.actors current combat PartySide) [ miraId ] "Bram is down"

              Expect.equal
                  (CombatOrders.actors current combat FoeSide)
                  [ wolfId; scoutId ]
                  "the stunned wolf cannot act"

              Expect.equal
                  (CombatOrders.targets current combat PartySide)
                  [ wolfId; greyId; scoutId ]
                  "a stunned foe can still be hit"

              Expect.equal
                  (CombatOrders.targets current combat FoeSide)
                  [ miraId ]
                  "the downed are no target while Mira stands (D2)"
          }

          property "one combatant's extra d20 moves nobody else's dice" genSeed
          <| fun seed ->
              let current =
                  arena |> fighting [ party miraId 20; foe wolfId 15 Close; party bramId 10; foe greyId 5 Close ]

              let play advantage =
                  let streams = Initiative.streams seed 4 (combatOf current)

                  freshRound
                      streams
                      current
                      [ // Not a check that wins an edge in the fight (#398): that would change the wolf's roll, not its dice.
                        order miraId (Check("tends a cut", SkillCheck Medicine, Medium, advantage, None))
                        attack wolfId bramId None
                        attack bramId wolfId (weaponOf bramId current)
                        attack greyId bramId None ]
                  |> _.Rolls
                  |> List.filter (fun roll -> actorOf roll <> Some miraId)

              Expect.equal (play Advantage) (play Normal) "the others roll the same" ]

// ---------- invariants: a fall during the round ----------

/// A round page holding the rolls (the rest is irrelevant to the check).
let private roundPage (rolls: RollResult list) : Page =
    { Number = 4
      Input = ""
      Actions = []
      Rolls = rolls
      Round = Some 1
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private genFight =
    gen {
        let! seed = genSeed
        let! miraHp = Gen.choose (1, 9)
        let! bramHp = Gen.choose (1, 12)
        let! wolfHp = Gen.choose (1, 11)
        let! greyHp = Gen.choose (1, 11)
        let! initiatives = Gen.listOfLength 4 (Gen.choose (1, 20))
        return seed, [ miraHp; bramHp; wolfHp; greyHp ], initiatives
    }

/// A generated fight's world: HP and initiative as drawn, everyone Close.
let private fightWorld (_: uint64, hps: int list, initiatives: int list) =
    let ids = [ miraId; bramId; wolfId; greyId ]
    let hurt = List.zip ids hps |> List.fold (fun current (id, hp) -> withHp id hp current) arena

    let order =
        List.zip ids initiatives
        |> List.map (fun (id, initiative) ->
            if id = miraId || id = bramId then party id initiative else foe id initiative Close)
        |> Initiative.sortOrder hurt

    hurt |> fighting order

let private playFight ((seed, _, _) as fight) =
    let current = fightWorld fight
    let combat = combatOf current
    // Last round Mira and Bram both went for the wolf, so they keep at it: foes can fall before their turn too, and
    // Bram retargets when Mira kills the wolf first.
    let lastRound: PlannedAction list =
        [ for attacker in [ miraId; bramId ] ->
              { Actor = attacker
                Intent = "attacks the wolf"
                Kind = Attack(wolfId, weaponOf attacker current) } ]

    let orders, _ = CombatOrders.withDefaults current combat lastRound []
    freshRound (Initiative.streams seed 4 combat) current orders

// ---------- round timers (#103) ----------

let private timerFight = arena |> fighting [ party miraId 20; foe wolfId 10 Near ]

/// The world after `rounds` round ends (no turns played): endRound's events folded in.
let private endRounds rounds (start: World) =
    List.init rounds id
    |> List.fold (fun current _ -> Evolve.fold current (Round.endRound current)) start

let private stunWolf minutes (current: World) =
    let after, _ = apply current [ AddCondition(wolfId, Stunned, Some minutes) ]
    after

let private wolfStunned (current: World) = current.Characters[wolfId].Conditions.ContainsKey Stunned

let private timerTests =
    testList
        "round timers"
        [ test "a timed condition in a fight becomes a round timer, with no minute expiry" {
              let stunned = stunWolf 1 timerFight
              Expect.equal stunned.Characters[wolfId].Conditions[Stunned] None "no minute expiry while the timer runs"

              Expect.equal
                  (combatOf stunned).Timers
                  [ { Who = wolfId
                      Condition = Stunned
                      EndsAfterRound = 11 } ]
                  "round 1 + 10"

              Expect.equal stunned.Clock timerFight.Clock "the clock is not touched"
          }

          test
              "a 1-minute feature or Concentration started in a fight ends after 10 rounds, though the clock stands still" {
              let sorcery = ClassFeatures.lasting timerFight InnateSorcery 1
              Expect.equal sorcery.EndsAfterRound (Some 11) "round 1 + 10"

              let started =
                  Evolve.fold
                      timerFight
                      [ FeatureStarted(miraId, sorcery)
                        ConcentrationStarted(
                            miraId,
                            { Spell = "bless"
                              Until = Spellcasting.until timerFight (Spells.For(Spells.Minutes 1))
                              EndsAfterRound = Spellcasting.untilRound timerFight (Spells.For(Spells.Minutes 1))
                              Holds = [] }
                        ) ]

              let holding (current: World) =
                  Active.has InnateSorcery current.Characters[miraId], current.Characters[miraId].Concentration.IsSome

              Expect.equal (holding (endRounds 10 started)) (true, true) "still in effect after 10 round ends"
              let over = endRounds 11 started
              Expect.equal (holding over) (false, false) "ended after round 11"
              Expect.equal over.Clock timerFight.Clock "the clock is not touched"

              // The fight ends in round 7 and another begins at round 1: four rounds are left, not eleven (#324).
              let seventh = endRounds 6 started

              let again =
                  Evolve.fold seventh (Clock.endFight seventh FightEnd.Won)
                  |> fighting [ party miraId 20; foe wolfId 10 Near ]

              Expect.equal (holding (endRounds 3 again)) (true, true) "the rounds left go into the next fight"
              Expect.equal (holding (endRounds 4 again)) (false, false) "and no more"
          }

          test "a 1-minute stun ends after 10 rounds" {
              let stunned = stunWolf 1 timerFight

              for rounds in 1..10 do
                  Expect.isTrue (wolfStunned (endRounds rounds stunned)) $"still stunned after {rounds} round ends"

              let over = endRounds 11 stunned
              Expect.isFalse (wolfStunned over) "gone at the end of round 11 (the stun lasted rounds 1..11)"
              Expect.isEmpty (combatOf over).Timers "timer cleared"
              Expect.equal (combatOf over).Round 12 "the next round"

              let ended = Round.endRound (endRounds 10 stunned)
              Expect.contains ended (ConditionRemoved(wolfId, Stunned)) "the event"
              Expect.contains ended (RoundTimerCleared(wolfId, Stunned)) "and the clearing"
          }

          test "Petrified has no duration; outside a fight a condition keeps minutes" {
              let forever, _ = apply timerFight [ AddCondition(wolfId, Petrified, None) ]
              Expect.isEmpty (combatOf forever).Timers "no timer"

              Expect.isTrue
                  ((endRounds 30 forever).Characters[wolfId].Conditions.ContainsKey Petrified)
                  "until magic removes it"

              // No minutes on any other condition is code's duration (#138): a stun is one round.
              let momentary, _ = apply timerFight [ AddCondition(wolfId, Stunned, None) ]
              Expect.isTrue (wolfStunned (endRounds 1 momentary)) "through the next round"
              Expect.isFalse (wolfStunned (endRounds 2 momentary)) "gone after it"

              let outside = stunWolf 5 arena

              Expect.equal
                  outside.Characters[wolfId].Conditions[Stunned]
                  (Some(GameTime(World.minutes arena.Clock + 5)))
                  "minutes"

              Expect.isNone outside.Combat "no fight"
              Expect.equal (Round.endRound outside) [] "nothing to end"
          }

          test "removing a condition clears its timer; a longer re-add replaces it" {
              let stunned = stunWolf 1 timerFight
              let removed, _ = apply stunned [ RemoveCondition(wolfId, Stunned) ]
              Expect.isEmpty (combatOf removed).Timers "removed: no timer"

              // A re-add with no minutes never removes the end (#138): the running timer is the later one.
              let again, _ = apply stunned [ AddCondition(wolfId, Stunned, None) ]

              Expect.equal
                  (combatOf again).Timers
                  [ { Who = wolfId
                      Condition = Stunned
                      EndsAfterRound = 11 } ]
                  "the timer stays"

              let longer = stunWolf 2 stunned

              Expect.equal
                  (combatOf longer).Timers
                  [ { Who = wolfId
                      Condition = Stunned
                      EndsAfterRound = 21 } ]
                  "re-timed"
          }

          test "a downed character's Unconscious is not expired by a timer" {
              let downed =
                  timerFight
                  |> update miraId (fun character ->
                      { character with
                          Life = Down
                          Conditions = Map [ Unconscious, None; Prone, None ] })

              let timed =
                  Evolve.fold
                      downed
                      [ RoundTimerSet
                            { Who = miraId
                              Condition = Unconscious
                              EndsAfterRound = 1 } ]

              let after = Evolve.fold timed (Round.endRound timed)
              Expect.isTrue (after.Characters[miraId].Conditions.ContainsKey Unconscious) "only healing wakes them"
              Expect.isEmpty (combatOf after).Timers "the timer is spent"
          }

          property "a timer ends its condition exactly at its round, whatever the length" (Gen.choose (1, 6))
          <| fun minutes ->
              let stunned = stunWolf minutes timerFight
              let ends = 1 + 10 * minutes
              Expect.isTrue (wolfStunned (endRounds (ends - 1) stunned)) "up to the round before"
              Expect.isFalse (wolfStunned (endRounds ends stunned)) "gone at its end"

          property "timers survive tear-out and fork: any cut of the log replays the same world" (Gen.choose (0, 25))
          <| fun cut ->
              let blank number events : Page =
                  { Number = number
                    Input = ""
                    Actions = []
                    Rolls = []
                    Round = None
                    Defaulted = None
                    Requested = []
                    Rejected = []
                    Repaired = false
                    Asides = None
                    Counter = None
                    ChapterTitle = None
                    Chronicle = None
                    Plotted = None
                    Arced = None
                    Interpreted = None
                    Cast = None
                    Setting = None
                    FirstOps = None
                    FirstRejected = None
                    Events = events
                    Beat = ""
                    Summary = ""
                    Narration = ""
                    Shot = None
                    ImagePrompt = None
                    Image = None
                    Audio = None
                    Timings = Map.empty }

              let began = world |> fighting [ party miraId 20; foe wolfId 10 Near ]
              let beginPage = blank 10 [ FightBegan(combatOf began) ]
              let basis = Evolve.ofPages [ blank 0 setupEvents; beginPage ]
              let _, stunEvents = apply basis [ AddCondition(wolfId, Stunned, Some 1) ]

              let pages, _ =
                  List.init 25 id
                  |> List.fold
                      (fun (pages, current) index ->
                          let events = Round.endRound current
                          pages @ [ blank (12 + index) events ], Evolve.fold current events)
                      ([ blank 0 setupEvents; beginPage; blank 11 stunEvents ], Evolve.fold basis stunEvents)

              let whole = Evolve.ofPages pages
              Expect.isFalse (wolfStunned whole) "over by now"

              let upTo = Evolve.ofPages (List.take (3 + cut) pages)

              Expect.equal
                  (Evolve.fold upTo (pages |> List.skip (3 + cut) |> List.collect _.Events))
                  whole
                  "a fork goes on as the parent did"

              // Cut at or before round 11's end the timer is still on the books, exactly as set.
              if cut < 11 then
                  Expect.equal
                      (combatOf upTo).Timers
                      [ { Who = wolfId
                          Condition = Stunned
                          EndsAfterRound = 11 } ]
                      "the timer was kept" ]

let private invariantTests =
    testList
        "invariants"
        [ test "a turn taken after falling earlier in the round is caught, whichever side fell" {
              let roll =
                  { Faces = [ 15 ]
                    Kept = 15
                    Modifier = 4
                    Total = 19
                    Advantage = Normal }

              let current =
                  arena |> withHp bramId 3 |> withHp wolfId 2 |> fighting [ foe wolfId 20 Close; party bramId 10 ]

              let bite = Attacked(wolfId, bramId, "Bite", roll, 18, true, false, 4)
              let swing = Attacked(bramId, wolfId, "Longsword", roll, 12, true, false, 6)

              let page rolls =
                  { roundPage rolls with
                      Events =
                          rolls
                          |> List.collect (function
                              | Attacked(_, target, _, _, _, true, _, amount) ->
                                  Harm.damage current.Characters[target] amount Piercing ""
                              | _ -> []) }

              Expect.equal
                  (Invariants.checkPage current (page [ bite; swing ]))
                  [ "page 4: Bram takes a turn while Down" ]
                  "downed by the bite"

              // Healed during the round, so the hits alone do not say who has fallen (#341).
              let healed =
                  { roundPage [ bite; swing ] with
                      Events = [ Healed(bramId, 7, { Current = 10; Max = 10; Temp = 0 }) ] }

              Expect.isEmpty (Invariants.checkPage current healed) "healed before the bite"

              Expect.equal
                  (Invariants.checkPage current (page [ swing; bite ]))
                  [ "page 4: Wolf takes a turn while Dead" ]
                  "killed by the swing"

              Expect.isEmpty
                  (Invariants.checkPage current (page [ bite; Skipped(bramId, "down") ]))
                  "a lost turn is fine"

              let miss = Attacked(wolfId, bramId, "Bite", roll, 18, false, false, 0)
              Expect.isEmpty (Invariants.checkPage current (page [ miss; swing ])) "a miss downs nobody"
          }

          test "a fall is read from the page's own wounds, not worked out again from the roll (#346)" {
              // A skeleton: a blow of 7 Bludgeoning would be 14 and fell it, but this 7 is a Fire Bolt's.
              let current =
                  arena
                  |> withHp wolfId 13
                  |> update wolfId (fun wolf ->
                      { wolf with
                          StatBlock = Some "skeleton" })
                  |> fighting [ party bramId 20; foe wolfId 10 Close ]

              let roll =
                  { Faces = [ 15 ]
                    Kept = 15
                    Modifier = 4
                    Total = 19
                    Advantage = Normal }

              let burnt = Attacked(bramId, wolfId, "Fire Bolt", roll, 12, true, false, 7)
              let bite = Attacked(wolfId, bramId, "Bite", roll, 18, false, false, 0)

              let broken kind =
                  Invariants.checkPage
                      current
                      { roundPage [ burnt; bite ] with
                          Events = Harm.damage current.Characters[wolfId] 7 kind "" }

              Expect.isEmpty (broken Fire) "still standing"
              Expect.equal (broken Bludgeoning) [ "page 4: Wolf takes a turn while Dead" ] "felled"
          }

          test "the order of battle must stay highest first" {
              let sorted = arena |> fighting [ party miraId 20; foe wolfId 12 Near ]
              Expect.isEmpty (Invariants.check arena sorted) "sorted"
              let unsorted = arena |> fighting [ foe wolfId 12 Near; party miraId 20 ]

              Expect.contains
                  (Invariants.check arena unsorted)
                  "the order of battle is not highest first (wolf 12 before mira 20)"
                  "caught"
          }

          test "the generated fights see falls during the round" {
              let falls =
                  sampled 200 genFight
                  |> Array.filter (fun fight ->
                      (playFight fight).Rolls
                      |> List.exists (function
                          | Skipped(_, ("down" | "dead")) -> true
                          | _ -> false))
                  |> Array.length

              Expect.isGreaterThan falls 20 $"{falls}/200 rounds have a turn lost to a fall"
          }

          property "the round runner never gives a fallen combatant a turn" genFight
          <| fun fight ->
              let current, outcome = fightWorld fight, playFight fight

              Expect.isEmpty
                  (Invariants.checkPage
                      current
                      { roundPage outcome.Rolls with
                          Events = outcome.Events })
                  "no turn while fallen"

              Expect.isEmpty (Invariants.check current outcome.World) "the world stays sound" ]

[<Tests>]
let tests =
    testList "combat round" [ initiativeTests; defaultTests; roundTests; timerTests; invariantTests ]
