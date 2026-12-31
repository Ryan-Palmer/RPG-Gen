/// Round pages in play (#99, docs/combat-rounds.md §3, §7, §9): a party attack starts a fight, code's default orders,
/// the Resolver's dropped ops, and the end of the round.
module RPGGen.Core.Tests.RoundPageTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private greyId = CharacterId "grey-wolf"
let private tamId = CharacterId "old-tam"

/// The fixture plus a second wolf; both wolves Hostile, Old Tam Indifferent.
let private arena =
    let built, _ = apply world [ npc "Grey Wolf" (Some "wolf") ]
    Evolve.fold built [ AttitudeChanged(wolfId, Hostile); AttitudeChanged(greyId, Hostile) ]

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private swordOf id (current: World) =
    World.itemsHeldBy id current |> List.tryFind (fun item -> item.Kind.IsWeapon) |> Option.map _.Id

let private miraStrikes target name = act miraId $"Mira stabs the {name}" (Attack(target, swordOf miraId arena))

let private pageOf (number: int) (play: RoundPlay) : Page =
    { Number = number
      Input = ""
      Actions = play.Orders
      Rolls = play.Outcome.Rolls
      Round = Some play.Round
      Defaulted = Some play.Defaulted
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
      Events = play.Outcome.Events
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private roundOne (seed: uint64) (current: World) (actions: PlannedAction list) =
    let foes = Combat.partyAttacks seed 3 current actions |> Combat.startingFoes current
    Combat.playRoundWith None seed 3 current foes [] actions

let private kill id (current: World) =
    { current with
        Characters =
            current.Characters.Change(
                id,
                Option.map (fun character ->
                    { character with
                        Life = Dead
                        Hp = { character.Hp with Current = 0 } })
            ) }

let private down id (current: World) =
    { current with
        Characters =
            current.Characters.Change(
                id,
                Option.map (fun character ->
                    { character with
                        Life = Down
                        Hp = { character.Hp with Current = 0 } })
            ) }

let private property name (generator: Gen<'a>) (check: 'a -> unit) =
    testPropertyWithConfig
        { FsCheckConfig.defaultConfig with
            maxTest = 200 }
        name
        (Prop.forAll (Arb.fromGen generator) check)

let private fresh id (current: World) =
    { current with
        Characters =
            current.Characters.Change(
                id,
                Option.map (fun character ->
                    { character with
                        Life = Alive
                        Hp =
                            { character.Hp with
                                Current = character.Hp.Max } })
            ) }

let startTests =
    testList
        "a fight starts"
        [ test "a party attack on a hostile foe that passes the guards" {
              Expect.equal (Combat.partyAttacks 7UL 3 arena [ miraStrikes wolfId "wolf" ]) [ wolfId, Close ] "the wolf"
          }

          test "a captive who is still Hostile is no foe of the next fight; one asleep wakes, one struck joins (#582)" {
              let tagged tag = Evolve.fold arena [ TagSet(EntityRef.Character greyId, tag) ]

              let foes current target = Combat.startingFoes current [ target, Close ] |> List.map fst

              Expect.equal (foes (tagged "tied-up") wolfId) [ wolfId ] "tied"
              Expect.equal (foes (tagged "prisoner") wolfId) [ wolfId ] "a prisoner"
              Expect.equal (foes (tagged "asleep") wolfId) [ wolfId; greyId ] "the noise wakes it"
              Expect.equal (foes (tagged "tied-up") greyId) [ greyId; wolfId ] "whoever is struck"
          }

          test "no attack, or a refused one, starts nothing" {
              Expect.isEmpty
                  (Combat.partyAttacks 7UL 3 arena [ act miraId "Mira looks around" (NoRoll "looks") ])
                  "no attack"

              Expect.isEmpty
                  (Combat.partyAttacks 7UL 3 arena [ act miraId "Mira hits Bram" (Attack(bramId, None)) ])
                  "a companion"

              Expect.isEmpty
                  (Combat.partyAttacks 7UL 3 arena [ act miraId "Mira lashes out" (Attack(tamId, None)) ])
                  "Old Tam is not hostile and not named"

              Expect.isEmpty (Combat.startingFoes arena []) "attitude alone starts no fight"
          }

          test "a named bystander can be attacked, and joins alone with the hostiles" {
              Expect.equal
                  (Combat.partyAttacks 7UL 3 arena [ act miraId "Mira strikes Old Tam" (Attack(tamId, None)) ])
                  [ tamId, Close ]
                  "named"

              Expect.equal
                  (Combat.startingFoes arena [ tamId, Close ])
                  [ tamId, Close; greyId, Near; wolfId, Near ]
                  "the attacked close, the hostiles near"
          }

          test "the foes are cut to eight combatants with the party" {
              let crowd, _ = apply arena [ for index in 1..8 -> npc $"Rat {index}" (Some "giant-rat") ]

              let crowd =
                  Evolve.fold
                      crowd
                      [ for character in crowd.Characters.Values do
                            if character.Concept.StartsWith "Rat" then
                                AttitudeChanged(character.Id, Hostile) ]

              Expect.hasLength (Combat.startingFoes crowd [ wolfId, Close ]) 6 "two members and six foes"
              Expect.equal (Combat.startingFoes crowd [ wolfId, Close ]).Head (wolfId, Close) "the attacked first"
          }

          test "no fight and no foes: no round to play" {
              Expect.isNone
                  (Combat.playRoundWith None 7UL 3 arena [] [] [ miraStrikes wolfId "wolf" ])
                  "nothing to play"
          } ]

let roundTests =
    testList
        "a round page"
        [ test "a ruling's answer reaches a round's turn by actor and Intent (#181)" {
              let intent = "Bram catches the grey wolf by the scruff and does not let go"
              let grab = act bramId intent (Contest(SkillCheck Athletics, greyId, SkillCheck Athletics))
              let orders = [ miraStrikes wolfId "wolf"; grab ]
              let answers = RulingAnswers.none.Add((bramId, intent), ContestAnswer Grapple)

              let play answered seed =
                  let foes = Combat.partyAttacks seed 3 arena orders |> Combat.startingFoes arena
                  Combat.playRoundAnswered None [] answered None seed 3 arena foes [] orders |> Option.get

              let won (round: RoundPlay) =
                  round.Outcome.Rolls
                  |> List.exists (function
                      | Contested(actor, _, opponent, _, true) -> actor = bramId && opponent = greyId
                      | _ -> false)

              let grappled (round: RoundPlay) =
                  round.Outcome.Events
                  |> List.exists (function
                      | ConditionAdded(who, Grappled, _) -> who = greyId
                      | _ -> false)

              // The first seed where Bram wins; the answer moves no die, so both rounds roll alike.
              let seed = [ 1UL .. 200UL ] |> List.find (play answers >> won)
              Expect.isTrue (won (play RulingAnswers.none seed)) "the same dice without the answer"
              Expect.isTrue (grappled (play answers seed)) "the answer grapples"
              Expect.isFalse (grappled (play RulingAnswers.none seed)) "the words find no grapple word"
          }

          test "round 1: the fight begins, initiative first, every combatant in initiative order" {
              let play = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              Expect.equal play.Round 1 "round 1"
              Expect.isTrue (play.Outcome.Events.Head.IsFightBegan) "FightBegan first"
              Expect.isTrue (play.Outcome.Rolls.Head.IsInitiative) "initiative first"
              let order = play.Fight.Order |> List.map _.Id
              Expect.equal (play.Orders |> List.map _.Actor) order "one order each, in initiative order"
              Expect.equal play.Defaulted [ bramId ] "Bram had no order: defaulted (party only)"
              Expect.isEmpty (Invariants.check arena play.Outcome.World) "the world stays sound"
              Expect.isEmpty (Invariants.checkPage arena (pageOf 3 play)) "the page is sound"
          }

          test "the same seed plays the same round" {
              let first = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              let again = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              Expect.equal again.Outcome.Rolls first.Outcome.Rolls "same dice"
          }

          test "round 2 repeats last round's attack for a member with no order, and foes act on code's defaults" {
              let one = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              let after = Evolve.fold one.Outcome.World (Combat.close one.Outcome.World)

              match after.Combat with
              | Some fight when fight.Round = 2 ->
                  let two = Combat.playRoundWith None 11UL 4 after [] one.Orders [] |> Option.get
                  Expect.equal two.Round 2 "round 2"
                  Expect.isFalse (two.Outcome.Events |> List.exists _.IsFightBegan) "no second start"

                  let foeOrders = two.Orders |> List.filter (fun order -> order.Actor = wolfId || order.Actor = greyId)

                  for order in foeOrders do
                      if after.Characters[order.Actor].Life = Alive then
                          Expect.isTrue order.Kind.IsAttack $"{order.Actor} attacks on code's default"

                  Expect.isEmpty (Invariants.checkPage after (pageOf 4 two)) "the page is sound"
              | _ -> () // the fight ended in round 1 on these dice; the next test covers endings
          }

          property
              "round pages keep every invariant, whatever the dice"
              (Gen.choose (0, System.Int32.MaxValue) |> Gen.map uint64)
          <| fun seed ->
              let play =
                  roundOne
                      seed
                      arena
                      [ miraStrikes wolfId "wolf"
                        act bramId "Bram swings at the grey wolf" (Attack(greyId, swordOf bramId arena)) ]
                  |> Option.get

              let closed = Evolve.fold play.Outcome.World (Combat.close play.Outcome.World)
              Expect.isEmpty (Invariants.check arena closed) "the world stays sound"
              Expect.isEmpty (Invariants.checkPage arena (pageOf 3 play)) "no turn while fallen" ]

let endTests =
    testList
        "the round's end"
        [ test "the Resolver's harm to combatants and its XP are dropped; other ops stay" {
              let fight = (roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get).Fight
              let toWolf = Damage(wolfId, "bitten", Nuisance, Piercing)
              let toTam = Damage(tamId, "a thrown pot", Nuisance, Bludgeoning)
              let fall = Fall(wolfId, 20, "shoved off the ledge")
              let xp = AwardXp("a fight won", Moderate)
              let kept, harm, dropped = Combat.dropResolverOps fight [ toWolf; toTam; fall; xp ]
              Expect.equal kept [ toTam; fall ] "a bystander's harm and a fall stay"
              Expect.equal harm [ toWolf ] "harm to a combatant"
              Expect.equal dropped [ xp ] "the XP"
          }

          test "the Resolver's Prone on combatants is dropped, unless they lost a contest this round (#117)" {
              let fight = (roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get).Fight

              let d20 =
                  { Faces = [ 12 ]
                    Kept = 12
                    Modifier = 0
                    Total = 12
                    Advantage = Normal }

              let wolfDown = AddCondition(wolfId, Prone, None)
              let bramDown = AddCondition(bramId, Prone, Some 1)
              let tamDown = AddCondition(tamId, Prone, None)
              let poisoned = AddCondition(bramId, Poisoned, Some 1)
              let shoved = Contested(miraId, d20, wolfId, d20, true)
              let held = Contested(bramId, d20, greyId, d20, false)
              let ops = [ wolfDown; bramDown; tamDown; poisoned ]
              let kept, prone, heroes = Combat.dropConditions world (Some fight) [ shoved; held ] [] ops
              Expect.equal kept [ wolfDown; tamDown ] "the shoved wolf, a bystander"
              Expect.equal heroes [ poisoned ] "a hero's other condition"
              Expect.equal prone [ bramDown ] "Bram was only hit"
              let keptNone, proneAll, _ = Combat.dropConditions world (Some fight) [] [] ops
              Expect.equal keptNone [ tamDown ] "no contest: no Prone in the fight"
              Expect.equal proneAll [ wolfDown; bramDown ] "both dropped"
          }

          test "every foe down: the fight is won, with code's XP once" {
              let play = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              let beaten = play.Outcome.World |> kill wolfId |> kill greyId
              let closing = Combat.close beaten
              Expect.contains closing (FightEnded FightEnd.Won) "won"

              let xp =
                  closing
                  |> List.choose (function
                      | XpGained(who, amount) -> Some(who, amount)
                      | _ -> None)
              // Two wolves, 50 XP each, shared by two: 50 each.
              Expect.equal xp [ miraId, 50; bramId, 50 ] "fight XP for each living member"
              Expect.isNone (Evolve.fold beaten closing).Combat "the fight is over"
          }

          test "the whole party down: the fight ends (PartyFell, D3)" {
              let play = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              let fallen = play.Outcome.World |> fresh wolfId |> fresh greyId |> down miraId |> down bramId
              // D3: a beaten party is captured or left for dead, not finished off: the dying become stable (#26).
              Expect.equal
                  (Combat.close fallen)
                  [ DeathSaveRolled(miraId, DeathSaves.stable)
                    DeathSaveRolled(bramId, DeathSaves.stable)
                    SecondsPassed 6
                    FightEnded FightEnd.PartyFell ]
                  "party fell"
          }

          test "a fight that only their animal still stands to win saves the dying heroes" {
              let play = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get

              let wonBy (bram: Character -> Character) =
                  let world = play.Outcome.World |> kill wolfId |> kill greyId |> down miraId |> fresh bramId

                  Combat.close
                      { world with
                          Characters = world.Characters.Change(bramId, Option.map bram) }

              let saved = DeathSaveRolled(miraId, DeathSaves.stable)

              let byDog =
                  wonBy (fun who ->
                      { who with
                          Class = None
                          StatBlock = Some "wolf" })

              Expect.contains byDog (FightEnded FightEnd.Won) "won"
              Expect.contains byDog saved "nobody is left to tend her"
              Expect.isFalse (wonBy id |> List.contains saved) "Bram stands, and may tend her"
          }

          test "a foe who is no longer hostile is out of the fight" {
              let play = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get

              let calm =
                  Evolve.fold
                      (play.Outcome.World |> fresh miraId |> kill wolfId)
                      [ AttitudeChanged(greyId, Indifferent) ]

              Expect.contains (Combat.close calm) (FightEnded FightEnd.Won) "won"
          }

          test "a foe alive and hostile somewhere else: the fight ends Routed, with XP only for the one beaten (#360)" {
              // Seed 12: Mira misses, so the wolf stays above half HP and its morale holds (#27: with Sneak Attack, seed 11 drives it off).
              let play = roundOne 12UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              let elsewhere = play.Outcome.World |> fresh miraId |> kill wolfId

              let gone = Evolve.fold elsewhere [ CharacterMoved(greyId, LocationId "ledge-cave") ]

              Expect.equal
                  (Combat.close gone)
                  [ SecondsPassed 6
                    FightEnded FightEnd.Routed
                    XpGained(miraId, 25)
                    XpGained(bramId, 25)
                    FoesPaid [ wolfId ] ]
                  "the dead wolf's 50 XP, shared; none for the one that got away"
          }

          test "a party that moves off is not a won fight" {
              // Seed 12: Mira misses, so the wolf stays above half HP and its morale holds (#27: with Sneak Attack, seed 11 drives it off).
              let play = roundOne 12UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              let standing = play.Outcome.World |> fresh wolfId |> fresh greyId |> fresh miraId |> fresh bramId
              let moved = Evolve.fold standing [ PartyMoved(LocationId "ledge-cave", standing.Party) ]
              Expect.equal (Combat.close moved) [ SecondsPassed 6; FightEnded FightEnd.Routed ] "never Won, never XP"
          }

          test "otherwise the next round begins" {
              let play = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              let standing = play.Outcome.World |> fresh wolfId |> fresh greyId |> fresh miraId |> fresh bramId
              Expect.equal (Combat.close standing) [ RoundBegan 2 ] "round 2"
          } ]

let private cave = LocationId "ledge-cave"

/// Round 2 of a fight Mira started on the wolf, with fresh party members and these orders.
let private roundTwo (seed: uint64) (orders: PlannedAction list) =
    let first = roundOne seed arena [ miraStrikes wolfId "wolf" ] |> Option.get

    let rested id (current: World) =
        { current with
            Characters =
                current.Characters.Change(
                    id,
                    Option.map (fun character ->
                        { character with
                            Conditions = Map.empty })
                ) }

    let ready =
        [ miraId; bramId; wolfId; greyId ]
        |> List.fold (fun current id -> current |> fresh id |> rested id) first.Outcome.World

    let next = Evolve.fold ready [ RoundBegan 2 ]
    Combat.playRoundWith None seed 4 next [] first.Orders orders |> Option.get

let private flees actor = act actor "runs for the cave" (Flee cave)

let fleeTests =
    testList
        "the party flees (#99, §3.2, #109)"
        [ property
              "everyone flees by one way: no parting hits (#397), then the party moves and the fight ends Fled, with XP only for foes gone before (#360)"
              (Gen.choose (1, 400))
              (fun seed ->
                  let play = roundTwo (uint64 seed) [ flees miraId; flees bramId ]
                  let world = play.Outcome.World

                  let standing = world.Party |> List.exists (fun id -> world.Characters[id].Life = Alive)

                  let attacksBy id =
                      play.Outcome.Rolls
                      |> List.filter (function
                          | Attacked(attacker, _, _, _, _, _, _, _) -> attacker = id
                          | _ -> false)
                      |> List.length

                  Expect.isFalse
                      (play.Outcome.Rolls
                       |> List.exists (function
                           | Refused _ -> true
                           | _ -> false))
                      "no flee is refused"

                  if standing then
                      // A foe whose morale broke before the party left (#100) counts as beaten.
                      let gone =
                          [ wolfId; greyId ]
                          |> List.filter (fun foe ->
                              play.Fight.Fled |> Option.defaultValue [] |> List.contains foe
                              || play.Outcome.Events |> List.contains (CombatantLeft(foe, LeftHow.Fled)))

                      let xp =
                          [ if not gone.IsEmpty then
                                for who in world.Party do
                                    XpGained(who, 25 * gone.Length)

                                FoesPaid(gone) ]

                      let left =
                          play.Outcome.Events
                          |> List.skipWhile (_.IsPartyMoved >> not)
                          |> List.map (function
                              | FoesPaid foes -> FoesPaid(List.sort foes |> List.rev)
                              | event -> event)

                      Expect.equal
                          left
                          ([ PartyMoved(cave, world.Party); SecondsPassed 12; FightEnded FightEnd.Fled ] @ xp)
                          "the party leaves; Fled"

                      Expect.equal world.PartyLocation cave "the party is at the cave"
                      Expect.isNone world.Combat "the fight is over"
                      // The wolf was Close: its own attack, and none as the party leaves its reach. A wolf whose
                      // morale broke in round 1 (#100: Pack, bloodied) has fled and makes none.
                      let wolfStayed = play.Fight.Order |> List.exists (fun combatant -> combatant.Id = wolfId)
                      Expect.equal (attacksBy wolfId) (if wolfStayed then 1 else 0) "its turn, no parting hit (#397)"
                  else
                      Expect.isSome world.Combat "nobody stands to leave: close decides (PartyFell)")

          test "only a foe that was Close when the round began strikes as the party leaves (#397)" {
              // The grey wolf stays away; Bram and Mira have enough health to stand whatever is rolled.
              let first = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get

              let attacks zone condition =
                  let ready =
                      [ miraId; bramId; wolfId; greyId ]
                      |> List.fold (fun current id -> fresh id current) first.Outcome.World
                      |> fun world ->
                          { world with
                              Characters =
                                  world.Characters
                                  |> Map.map (fun id character ->
                                      if id = wolfId then
                                          { character with
                                              Conditions = condition }
                                      elif id = greyId then
                                          { character with Life = Dead }
                                      else
                                          { character with
                                              Conditions = Map.empty
                                              Hp =
                                                  { character.Hp with
                                                      Current = 99
                                                      Max = 99 } }) }

                  let next = Evolve.fold ready [ ZoneChanged(wolfId, zone); RoundBegan 2 ]

                  let play =
                      Combat.playRoundWith
                          None
                          11UL
                          4
                          next
                          []
                          first.Orders
                          [ flees miraId; act bramId "Bram guards" (Dodge "guards") ]
                      |> Option.get

                  Expect.equal play.Outcome.World.PartyLocation cave "the party left"

                  play.Outcome.Rolls
                  |> List.filter (function
                      | Attacked(attacker, _, _, _, _, _, _, _) -> attacker = wolfId
                      | _ -> false)
                  |> List.length

              Expect.equal (attacks Close Map.empty) 2 "its turn, then the last strike"
              Expect.equal (attacks Near Map.empty) 1 "it closed in during the round: its turn alone"
              Expect.equal (attacks Far Map.empty) 0 "too far for either"
              Expect.equal (attacks Close (Map [ Unconscious, None ])) 0 "one that cannot act strikes nobody"
          }

          testList
              "each hero answers for their own act as the party leaves (#397)"
              [ // The wolf and the grey wolf are Close all round; both heroes stand whatever is rolled.
                let ready change =
                    (roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get).Outcome.World
                    |> fun world ->
                        { world with
                            Characters =
                                world.Characters
                                |> Map.map (fun id character ->
                                    let hp = if List.contains id world.Party then 99 else 11

                                    change
                                        id
                                        { character with
                                            Life = Alive
                                            Conditions = Map.empty
                                            Hp =
                                                { character.Hp with
                                                    Current = hp
                                                    Max = hp } }) }
                    |> fun world ->
                        Evolve.fold world [ ZoneChanged(wolfId, Close); ZoneChanged(greyId, Close); RoundBegan 2 ]

                let leaving world orders =
                    let play = Combat.playRoundWith None 11UL 4 world [] [] orders |> Option.get
                    Expect.equal play.Outcome.World.PartyLocation cave "the party left"
                    let inTurns = play.Outcome.Turns |> List.sumBy (snd >> List.length)

                    let parting =
                        play.Outcome.Rolls
                        |> List.skip inTurns
                        |> List.choose (function
                            | Attacked(foe, target, _, _, _, _, _, _) -> Some(foe, target)
                            | _ -> None)

                    play, parting

                let same _ character = character
                let guards id = act id "guards" (Dodge "guards")

                let refused (play: RoundPlay) = play.Outcome.Rolls |> List.exists _.IsRefused

                test "one runs while the other strikes: both leave, and only the one who struck is struck at" {
                    let orders = [ flees miraId; act bramId "Bram strikes" (Attack(wolfId, None)) ]
                    let play, parting = leaving (ready same) orders
                    Expect.isNonEmpty parting "a parting hit"
                    Expect.all parting (fun (_, target) -> target = bramId) "never at Mira"
                    Expect.isFalse (refused play) "nothing is refused"

                    Expect.isTrue
                        (play.Outcome.Rolls
                         |> List.exists (function
                             | Attacked(who, _, _, _, _, _, _, _) -> who = bramId
                             | _ -> false))
                        "Bram struck"
                }

                test "one who stays keeps the fight on, and the reason is told beside a blow" {
                    let why = "Bram stays, so the party does not leave"

                    let orders =
                        [ act miraId "Mira strikes" (Attack(wolfId, None))
                          guards bramId
                          act miraId "leaves" (Impossible why) ]

                    let play = Combat.playRoundWith None 11UL 4 (ready same) [] [] orders |> Option.get
                    Expect.isFalse (play.Outcome.Events |> List.exists _.IsPartyMoved) "nobody left"

                    Expect.equal
                        (play.Outcome.Rolls
                         |> List.choose (function
                             | Refused(who, reason) -> Some(who, reason)
                             | _ -> None))
                        [ miraId, why ]
                        "the reason, as it is"
                }

                test "an act and then leaving is played as the act, whichever comes first" {
                    for orders in [ [ guards miraId; flees miraId ]; [ flees miraId; guards miraId ] ] do
                        let play, parting = leaving (ready same) (orders @ [ flees bramId ])
                        Expect.all parting (fun (_, target) -> target = miraId) "at Mira alone"
                        Expect.equal parting.Length 2 "by both wolves"
                        Expect.isFalse (refused play) "leaving is not a second act"
                }

                test "words and an act the rules forbid are no act: no parting hit" {
                    for kind in [ NoRoll "calls out"; Impossible "nobody holds it" ] do
                        let _, parting = leaving (ready same) [ act miraId "x" kind; flees miraId; flees bramId ]
                        Expect.isEmpty parting $"%A{kind}"
                }

                test "an act refused on its turn is no act: no parting hit" {
                    // Nobody holds that weapon, so the turn comes to nothing.
                    let orders =
                        [ act bramId "Bram strikes" (Attack(wolfId, Some(ItemId "no-such-blade"))); flees miraId ]

                    let play, parting = leaving (ready same) orders
                    Expect.isTrue (refused play) "the blow is refused"
                    Expect.isEmpty parting "no parting hit"
                }

                test "why a forbidden act did not happen is kept beside the leaving" {
                    let orders =
                        [ act miraId "Mira casts a spell" (Impossible "Mira knows no magic")
                          flees miraId
                          flees bramId ]

                    let play, _ = leaving (ready same) orders
                    Expect.contains play.Outcome.Rolls (Refused(miraId, "Mira knows no magic")) "its own reason"
                }

                test "when the last foe falls there is nothing to run from: the fight is won, and the party stays" {
                    let nearlyWon =
                        ready (fun id character ->
                            if id = greyId then
                                { character with Life = Dead }
                            elif id = wolfId then
                                { character with
                                    Hp = { character.Hp with Current = 1 } }
                            else
                                character)

                    let orders = [ act bramId "Bram strikes" (Attack(wolfId, None)); flees miraId ]

                    let won =
                        [ 1UL .. 40UL ]
                        |> List.map (fun seed ->
                            Combat.playRoundWith None seed 4 nearlyWon [] [] orders |> Option.get |> _.Outcome)
                        |> List.filter (fun outcome -> outcome.World.Characters[wolfId].Life = Dead)

                    Expect.isNonEmpty won "some blows land"

                    for outcome in won do
                        Expect.isFalse (outcome.Events |> List.exists _.IsPartyMoved) "nobody left"

                        let ends =
                            outcome.Events @ Combat.close outcome.World
                            |> List.choose (function
                                | FightEnded how -> Some how
                                | _ -> None)

                        Expect.equal ends [ FightEnd.Won ] "won, once"
                }

                test "a member with no order of their own goes along, unhurt" {
                    let play, parting = leaving (ready same) [ flees miraId ]
                    Expect.isEmpty parting "no parting hit"
                    Expect.equal play.Defaulted [ bramId ] "code gave Bram's order"
                }

                test "a member with no order does not run when the party cannot leave that way" {
                    let nowhere = act miraId "runs" (Flee(LocationId "nowhere"))

                    let play =
                        Combat.playRoundWith
                            None
                            11UL
                            4
                            (ready same)
                            []
                            [ act bramId "strikes" (Attack(wolfId, None)) ]
                            [ nowhere ]
                        |> Option.get

                    let bram = play.Orders |> List.filter (fun order -> order.Actor = bramId) |> List.map _.Kind
                    Expect.equal bram [ Attack(wolfId, None) ] "Bram fights on"

                    Expect.isFalse
                        (play.Outcome.Rolls
                         |> List.exists (function
                             | Refused(who, _) -> who = bramId
                             | _ -> false))
                        "and does not lose his turn"
                }

                test "one who is down or cannot act is carried, and nobody strikes at them" {
                    let held =
                        ready (fun id character ->
                            if id = bramId then
                                { character with
                                    Conditions = Map [ Paralyzed, None ] }
                            else
                                character)

                    let down =
                        ready (fun id character ->
                            if id = bramId then
                                { character with
                                    Life = Down
                                    Hp = { character.Hp with Current = 0 } }
                            else
                                character)

                    for world in [ held; down ] do
                        let play, parting = leaving world [ guards miraId; flees miraId ]
                        Expect.all parting (fun (_, target) -> target = miraId) "at Mira alone"

                        Expect.equal
                            play.Outcome.World.Characters[bramId].Location
                            cave
                            "Bram is out of the fight with her"

                        let told = RoundTurns.ofRound world play.Outcome.World play.Orders play.Outcome

                        Expect.equal
                            told.Leaving
                            (Some
                                { Away = [ miraId ]
                                  Carried = [ bramId ]
                                  Strikers = parting |> List.map fst })
                            "told"

                        Expect.contains (RoundTurns.ids told) RoundTurns.endId "with a line of its own"
                } ]

          test "a flee toward a place with no way there is refused" {
              let nowhere = act miraId "runs" (Flee(LocationId "the-moon"))
              let play = roundTwo 11UL [ nowhere; { nowhere with Actor = bramId } ]
              Expect.contains play.Outcome.Rolls (Refused(miraId, "there is no such way out of here")) "refused"
              Expect.isSome play.Outcome.World.Combat "the fight goes on"
          }

          test "in a fight the Resolver cannot move a combatant or the party" {
              let play = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              let world = play.Outcome.World
              let refused op = Decide.decide (ctx [ 9 ]) world op |> Result.isError
              Expect.isTrue (refused (MoveCharacter(greyId, Place "ledge-cave"))) "a combatant"
              Expect.isTrue (refused (MoveParty cave)) "the party"
              Expect.isFalse (refused (MoveCharacter(tamId, Place "ledge-cave"))) "a bystander may move"
          } ]

let private causes (current: World) (ids: CharacterId list) : Decide.Context =
    { ctx [ 9 ] with
        MayStopFighting = Set.ofList ids
        RoundPage = true
        Budget = Decide.Budget.Unchecked }

let private yields actor = act actor "throws down the sword" (Yield "we yield")

let endingTests =
    testList
        "fight endings (#101, §3.2)"
        [ test "a foe stops fighting only with a cause this round" {
              let world = (roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get).Outcome.World
              let calm = SetAttitude(greyId, Indifferent)
              Expect.isError (Decide.decide (causes world []) world calm) "no cause: refused"
              Expect.isOk (Decide.decide (causes world [ greyId ]) world calm) "a cause: accepted"
              Expect.isOk (Decide.decide (causes world []) world (SetAttitude(tamId, Friendly))) "a bystander"
          }

          test "the causes: a party member's social check that succeeds, or the foe's own yield" {
              // Seed 12: Mira misses, so the wolf stays above half HP and its morale holds (#27: with Sneak Attack, seed 11 drives it off).
              let world = (roundOne 12UL arena [ miraStrikes wolfId "wolf" ] |> Option.get).Outcome.World

              let d20 =
                  { Faces = [ 15 ]
                    Kept = 15
                    Modifier = 2
                    Total = 17
                    Advantage = Normal }

              let talked success = Checked(miraId, SkillCheck Intimidation, 15, d20, success)
              Expect.equal (Combat.stopCauses world [] [ talked true ]) (set [ wolfId; greyId ]) "every foe"
              Expect.isEmpty (Combat.stopCauses world [] [ talked false ]) "a failed check is no cause"

              Expect.equal
                  (Combat.stopCauses world [ act greyId "the grey wolf slinks back" (Yield "whimpers") ] [])
                  (set [ greyId ])
                  "its own yield"

              Expect.isEmpty (Combat.stopCauses arena [] [ talked true ]) "no fight, no foes"
          }

          test "a foe that yielded takes no turn, is no target, and counts for the fight's XP" {
              let one = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get

              let ready =
                  Evolve.fold
                      (one.Outcome.World |> fresh miraId |> fresh bramId |> fresh wolfId |> fresh greyId)
                      [ AttitudeChanged(greyId, Indifferent); RoundBegan 2 ]

              let two = Combat.playRoundWith None 11UL 4 ready [] [] [] |> Option.get
              Expect.contains two.Outcome.Rolls (Skipped(greyId, "yielded")) "no turn"
              Expect.isFalse (two.Orders |> List.exists (fun order -> order.Actor = greyId)) "no default order"
              Expect.isFalse (CombatOrders.targets ready (two.Fight) PartySide |> List.contains greyId) "no target"

              let lastRound = [ act miraId "Mira stabs the Grey Wolf" (Attack(greyId, swordOf miraId arena)) ]
              let again = Combat.playRoundWith None 11UL 4 ready [] lastRound [] |> Option.get

              Expect.isFalse
                  (again.Orders |> List.exists (fun order -> order.Kind = Attack(greyId, swordOf miraId arena)))
                  "Mira's default does not go back to a foe that yielded"

              let won = two.Outcome.World |> fresh miraId |> kill wolfId
              let closing = Combat.close won
              Expect.contains closing (FightEnded FightEnd.Won) "won by a kill and a yield"
              Expect.contains closing (XpGained(miraId, 50)) "both wolves count (100 XP shared by two)"
          }

          test "the whole party yields: the foes accept, the fight ends Surrendered, with no XP" {
              // Seed 12: Mira misses, so the wolf stays above half HP and its morale holds (#27: with Sneak Attack, seed 11 drives it off).
              let play = roundTwo 12UL [ yields miraId; yields bramId ]
              Expect.contains play.Outcome.Rolls (Skipped(wolfId, "the party yields")) "the wolf stops"

              Expect.isFalse
                  (play.Outcome.Rolls |> List.exists (fun roll -> roll.IsAttacked || roll.IsRefused))
                  "no blow, no refusal"

              Expect.equal (List.last play.Outcome.Events) (FightEnded FightEnd.Surrendered) "surrendered"
              Expect.isNone play.Outcome.World.Combat "the fight is over"
              Expect.isFalse (play.Outcome.Events |> List.exists _.IsXpGained) "no XP"
              Expect.isEmpty (Combat.close play.Outcome.World) "nothing left to close"
          }

          test "one member yields while another fights: the yield is refused" {
              let play = roundTwo 11UL [ yields miraId; act bramId "Bram guards" (Dodge "guards") ]
              Expect.contains play.Outcome.Rolls (Refused(miraId, "the party yields together")) "refused"
              Expect.isSome play.Outcome.World.Combat "the fight goes on"
          }

          test "a named bystander attacked turns Hostile as the fight begins, so he fights" {
              let play =
                  roundOne 11UL arena [ act miraId "Mira strikes Old Tam" (Attack(tamId, swordOf miraId arena)) ]
                  |> Option.get

              Expect.equal play.Outcome.Events.Head (AttitudeChanged(tamId, Hostile)) "hostile first"
              Expect.isFalse (play.Outcome.Rolls |> List.contains (Skipped(tamId, "yielded"))) "not yielded"
          } ]

let ambushTests =
    testList
        "StartFight (#101, §3.1)"
        [ test "accepted for present, living, Hostile NPCs, with no events; refused otherwise" {
              let decide op = Decide.decide (ctx [ 9 ]) arena op
              let start foes = StartFight(foes, true, "the wolves spring")
              Expect.equal (decide (start [ wolfId; greyId ])) (Ok []) "accepted, nothing yet"
              Expect.isError (decide (start [])) "no foes"
              Expect.isError (decide (start [ tamId ])) "Old Tam is not hostile"
              Expect.isError (decide (start [ miraId ])) "a party member"
              Expect.isError (decide (start [ CharacterId "ghost" ])) "nobody"
              Expect.isError (Decide.decide (ctx [ 9 ]) (kill wolfId arena) (start [ wolfId ])) "dead"

              let away = Evolve.fold arena [ CharacterMoved(wolfId, cave) ]
              Expect.isError (Decide.decide (ctx [ 9 ]) away (start [ wolfId ])) "not here"

              let fighting = (roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get).Outcome.World
              Expect.isError (Decide.decide (ctx [ 9 ]) fighting (start [ greyId ])) "a fight is on"
          }

          test "at commit the fight begins with the foes Near; the surprised party rolls at Disadvantage" {
              let events, rolls = Combat.ambush 11UL 5 arena [ StartFight([ wolfId; greyId ], true, "ambush") ]

              match events with
              | [ FightBegan fight ] ->
                  Expect.equal fight.Round 1 "round 1 is the next page"
                  Expect.equal fight.StartedOnPage 5 "this page"

                  Expect.equal
                      (fight.Order
                       |> List.filter (fun combatant -> combatant.Side = FoeSide)
                       |> List.map _.Zone
                       |> List.distinct)
                      [ Some Near ]
                      "foes Near"

                  Expect.equal
                      (fight.Order |> List.filter (fun combatant -> combatant.Side = PartySide)).Length
                      2
                      "the party"
              | other -> failtestf "one FightBegan, got %A" other

              for roll in rolls do
                  match roll with
                  | Initiative(who, d20, _) when who |> List.exists (fun id -> List.contains id arena.Party) ->
                      Expect.equal d20.Advantage Disadvantage "surprised"
                  | Initiative(_, d20, _) -> Expect.equal d20.Advantage Normal "the foes are not"
                  | other -> failtestf "only initiative: %A" other

              let _, calm = Combat.ambush 11UL 5 arena [ StartFight([ wolfId ], false, "they attack") ]

              for roll in calm do
                  match roll with
                  | Initiative(_, d20, _) -> Expect.equal d20.Advantage Normal "no surprise"
                  | _ -> ()
          }

          test "foes that are no longer Hostile after the page's ops start nothing; a running fight is not restarted" {
              let calmed = Evolve.fold arena [ AttitudeChanged(wolfId, Indifferent) ]
              Expect.equal (Combat.ambush 11UL 5 calmed [ StartFight([ wolfId ], false, "x") ]) ([], []) "none left"

              let started, _ = Combat.ambush 11UL 5 calmed [ StartFight([ wolfId; greyId ], false, "x") ]

              match started with
              | [ FightBegan fight ] ->
                  Expect.isFalse
                      (fight.Order |> List.exists (fun combatant -> combatant.Id = wolfId))
                      "the wolf stays out"
              | other -> failtestf "one FightBegan, got %A" other

              let fighting = (roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get).Outcome.World

              Expect.equal
                  (Combat.ambush 11UL 5 fighting [ StartFight([ greyId ], false, "x") ])
                  ([], [])
                  "one fight at a time"

              Expect.equal (Combat.ambush 11UL 5 arena []) ([], []) "no op, no fight"
          }

          test "the next page plays round 1 of the ambush" {
              let events, _ = Combat.ambush 11UL 5 arena [ StartFight([ wolfId; greyId ], true, "ambush") ]
              let begun = Evolve.fold arena events
              let one = Combat.playRoundWith None 11UL 6 begun [] [] [] |> Option.get
              Expect.equal one.Round 1 "round 1"
              Expect.isFalse (one.Outcome.Events |> List.exists _.IsFightBegan) "no second start"
              Expect.isEmpty (Invariants.checkPage begun (pageOf 6 one)) "the page is sound"
          } ]

/// A won shove or grapple on a round page (#133): code adds the condition in the contest turn (a grapple with a round
/// timer), and the Resolver's copy, kept by `dropConditions` for a contest loser, is then dropped by
/// `Rulings.dropApplied`.
let contestTests =
    let won (play: RoundPlay) =
        play.Outcome.Rolls
        |> List.exists (function
            | Contested(actor, _, opponent, _, true) -> actor = bramId && opponent = wolfId
            | _ -> false)

    let plays intent =
        [ for seed in 1UL .. 40UL ->
              roundTwo seed [ act bramId intent (Contest(SkillCheck Athletics, wolfId, SkillCheck Athletics)) ] ]
        |> List.filter won

    testList
        "a won shove or grapple in a fight (#133)"
        [ test "a won shove knocks the foe Prone, and the Resolver's Prone is dropped" {
              let shoves = plays "Bram shoves the wolf"
              Expect.isNonEmpty shoves "some seed wins the contest"

              for play in shoves do
                  Expect.contains play.Outcome.Events (ConditionAdded(wolfId, Prone, None)) "Prone by rule"
                  let prone = AddCondition(wolfId, Prone, None)
                  let outcome = play.Outcome

                  let kept, _, _ =
                      Combat.dropConditions outcome.World (Some play.Fight) outcome.Rolls outcome.Events [ prone ]

                  Expect.equal kept [ prone ] "kept for a contest loser"

                  let unapplied, dropped = Rulings.dropApplied play.Outcome.World play.Outcome.Events [] kept

                  Expect.isEmpty unapplied "then dropped: code applied it"
                  Expect.equal (dropped |> List.map _.Op) [ prone ] ""
          }

          test "a won grapple holds the foe on a round timer" {
              let grapples = plays "Bram grapples the wolf"
              Expect.isNonEmpty grapples "some seed wins the contest"

              for play in grapples do
                  Expect.isTrue
                      (play.Outcome.Events
                       |> List.exists (function
                           | RoundTimerSet timer -> timer.Who = wolfId && timer.Condition = Grappled
                           | _ -> false))
                      "Grappled for 10 rounds"
          } ]

/// The turns a round records and how they are told (#210, docs/design/beat-dice.md).
let turnTests =
    testList
        "a round's turns (#210)"
        [ property
              "the turns hold every roll between the initiative and the round's end, in order, one per combatant"
              (Gen.choose (1, 200))
              (fun seed ->
                  let play = roundTwo (uint64 seed) [ flees miraId; flees bramId ]
                  let turnRolls = play.Outcome.Turns |> List.collect snd
                  let initiative = play.Outcome.Rolls |> List.takeWhile _.IsInitiative

                  Expect.equal
                      (play.Outcome.Rolls |> List.skip initiative.Length |> List.truncate turnRolls.Length)
                      turnRolls
                      "the turns' rolls in order"

                  Expect.equal
                      (play.Outcome.Turns |> List.map fst)
                      (play.Fight.Order |> List.map _.Id)
                      "one turn per combatant, in initiative order"

                  let events = play.Fight.Order |> List.collect (fun one -> play.Outcome.Taken[one.Id].Events)

                  // Every wound of this fight is struck on somebody's turn.
                  Expect.equal
                      (events |> List.filter _.IsDamaged)
                      (play.Outcome.Events |> List.filter _.IsDamaged)
                      "each turn has its own events, in order (#400)"

                  // A turn begins as the one before it ended, but for what a turn's start changes.
                  let hurt (world: World) = world.Characters.Values |> Seq.map _.Hp.Current |> Seq.toList

                  for before, next in play.Fight.Order |> List.map _.Id |> List.pairwise do
                      let taken = play.Outcome.Taken[before]

                      Expect.equal
                          (hurt play.Outcome.Taken[next].Began)
                          (hurt (Evolve.fold taken.Began taken.Events))
                          "each turn's world as it began (#400)"

                  let round = RoundTurns.ofRound arena play.Outcome.World play.Orders play.Outcome

                  Expect.equal
                      (round.End.Length)
                      (play.Outcome.Rolls.Length - initiative.Length - turnRolls.Length)
                      "the rolls after every turn are the round's end (opportunity attacks as the party leaves)")

          test "round 1: the initiative is told apart, and a turn's orders go with it" {
              let play = roundOne 12UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              let round = RoundTurns.ofRound arena play.Outcome.World play.Orders play.Outcome
              Expect.isNonEmpty round.Initiative "initiative"
              Expect.isTrue (round.Initiative |> List.forall _.IsInitiative) "only initiative"
              let mira = round.Turns |> List.find (fun turn -> turn.Who = miraId)
              Expect.equal (mira.Orders |> List.map _.Intent) [ "Mira stabs the wolf" ] "Mira's order"
              Expect.isTrue (RoundTurns.struck mira) "Mira's attack struck"
              Expect.equal (RoundTurns.ids round |> List.head) (TurnId(Id.character (List.head round.Turns).Who)) "ids"
          }

          test "a turn that only lost its turn to death is not told; one whose combatant lives is" {
              let skipped = [ Skipped(wolfId, "dead") ]

              let outcome: RoundOutcome =
                  { World = arena
                    Rolls = skipped @ [ Skipped(bramId, "stunned") ]
                    Events = []
                    Fallbacks = []
                    Added = []
                    Turns = [ wolfId, skipped; bramId, [ Skipped(bramId, "stunned") ] ]
                    Taken = Map.empty
                    Demanded = []
                    Felled = [] }

              let slain = Evolve.fold arena [ LifeChanged(wolfId, Dead) ]

              let round = RoundTurns.ofRound arena slain [] outcome
              Expect.equal (round.Turns |> List.map _.Who) [ bramId ] "the dead wolf's lost turn is left out"
              Expect.isEmpty round.End "nothing after the turns"
          }

          test "a saving throw against the turn's spell is the turn's blow; a refusal is not" {
              let roll =
                  { Faces = [ 4 ]
                    Kept = 4
                    Modifier = 0
                    Total = 4
                    Advantage = Normal }

              let save = Checked(wolfId, SavingThrow Dexterity, 13, roll, false)

              let turn: RoundTurns.Told =
                  { Id = TurnId "mira"
                    Who = miraId
                    Orders = []
                    Rolls = [ save ]
                    Said = None }

              Expect.isTrue (RoundTurns.struck turn) "the wolf's save is Mira's blow"

              Expect.isFalse
                  (RoundTurns.struck
                      { turn with
                          Rolls = [ Refused(miraId, "not holding a longbow") ] })
                  "a refusal strikes nothing"
          }

          test "the beat joins the lines in code's order; a line for an unnamed turn or a second line is dropped" {
              let round: RoundTurns.Round =
                  { Initiative = []
                    Turns =
                      [ for id in [ miraId; wolfId ] ->
                            { Id = TurnId(Id.character id)
                              Who = id
                              Orders = []
                              Rolls = []
                              Said = None } ]
                    End = [ Skipped(bramId, "x") ]
                    Leaving = None }

              let line id text = { Turn = TurnId id; Line = text }

              let names = Map.ofList [ miraId, "Mira"; wolfId, "Grey Wolf" ]
              let plain id = $"PLAIN {Id.turn id}"
              let joined = RoundTurns.beat (fun id -> names[id]) plain

              let beat, gaps =
                  joined
                      round
                      [ line "wolf" "The wolf snaps."
                        line "mira" "Mira lunges."
                        line "mira" "Again."
                        line "pip" "Pip?" ]

              Expect.equal
                  beat
                  "Mira lunges. The wolf snaps. PLAIN round-end."
                  "code's order, and its plain line for the end"

              Expect.equal
                  gaps
                  { Missing = 1
                    Dropped = 2
                    Doubled = 0 }
                  "no line for the end; the second Mira line and Pip's are dropped"

              // Code's own line (#400): the Resolver is not asked for that turn, and code's stands whatever it writes.
              let coded = round |> RoundTurns.withLines (Map.ofList [ miraId, "Mira gets up." ])
              Expect.equal (RoundTurns.ids coded) [ TurnId "wolf"; RoundTurns.endId ] "Mira's is written"

              Expect.equal
                  (joined coded [ line "mira" "Mira stumbles."; line "wolf" "The wolf snaps." ])
                  ("Mira gets up. The wolf snaps. PLAIN round-end.",
                   { Missing = 1
                     Dropped = 1
                     Doubled = 0 })
                  "in the turns' order"

              // The Resolver gives another turn code's line again, or a hero that code told: that turn gets the plain line.
              for again in [ "Mira gets up; Mira does not attack"; "Mira strikes at it again." ] do
                  Expect.equal
                      (joined coded [ line "wolf" again; line "round-end" "All is still." ])
                      ("Mira gets up. PLAIN wolf. All is still.",
                       { Missing = 1
                         Dropped = 1
                         Doubled = 1 })
                      again

              Expect.equal
                  (joined coded [ line "wolf" "Mira reels as the Grey Wolf snaps."; line "round-end" "All is still." ]
                   |> snd)
                  RoundTurns.Gaps.None
                  "the wolf's own act, though it opens with her"

              Expect.equal
                  (joined round [ line "mira" "All is still."; line "wolf" "All is still."; line "round-end" "Dawn." ])
                  ("All is still. PLAIN wolf. Dawn.",
                   { Missing = 1
                     Dropped = 1
                     Doubled = 1 })
                  "one line for two turns"

              // A line that opens with another turn-taker and leaves out its own is the other's: each keeps their own.
              Expect.equal
                  (joined
                      round
                      [ line "mira" "Grey Wolf snaps at the air."
                        line "wolf" "Grey Wolf snaps at the air."
                        line "round-end" "Dawn." ])
                  ("PLAIN mira. Grey Wolf snaps at the air. Dawn.",
                   { Missing = 1
                     Dropped = 1
                     Doubled = 1 })
                  "the wolf's line, written twice"

              Expect.equal
                  (joined
                      round
                      [ line "mira" "The wolf snaps."; line "wolf" "The wolf snaps."; line "round-end" "Dawn." ]
                   |> fst)
                  "PLAIN mira. The wolf snaps. Dawn."
                  "the one that the words name keeps them"

              Expect.equal
                  (joined
                      round
                      [ line "mira" "Mira lunges."
                        line "wolf" "Mira is bitten by the beast."
                        line "round-end" "Dawn." ]
                   |> snd)
                  RoundTurns.Gaps.None
                  "with no turn told by code, a line stands as written"

              Expect.equal
                  (joined coded [ line "wolf" "Mira is bitten by the wolf."; line "round-end" "Dawn." ] |> snd)
                  RoundTurns.Gaps.None
                  "one word of its name is enough"

              let all =
                  { round with End = [] }
                  |> RoundTurns.withLines (Map.ofList [ miraId, "Mira gets up."; wolfId, "It waits." ])

              Expect.equal (RoundTurns.ids all) [ RoundTurns.endId ] "an answer has a turn to name"

              Expect.equal
                  (joined all [ line "round-end" "Quiet." ])
                  ("Mira gets up. It waits.", RoundTurns.Gaps.None)
                  "code's"
          } ]

let private guardTests =
    // The #210 skirmish record (17 Dec): the wolf dies this round, and the answer makes "Grey Wolf" again; later the
    // answer destroys the party's gear "because the wolf is dead".
    let killed = Evolve.fold arena [ LifeChanged(greyId, Dead) ]
    let roundCtx = { ctx [ 4 ] with RoundPage = true }
    let recreate = npc "Grey Wolf" (Some "wolf")

    testList
        "resolver guards (#220, #221)"
        [ test "a round page refuses a body made again, and any page refuses a live twin" {
              Expect.isError (Decide.decide roundCtx killed recreate) "dead here, round page: refused"

              let _, _, refused = Decide.applyOps roundCtx killed [ recreate ]
              Expect.stringContains refused.Head.Errors.Head "is dead here" "the message says why"
          }

          test "a body under a name that says it is dead is no new foe (#524)" {
              for name in [ "Dead Grey Wolf"; "Slain Grey Wolf"; "Body of the Grey Wolf"; "Grey Wolf Carcass" ] do
                  Expect.isError (Decide.decide roundCtx killed (npc name (Some "wolf"))) name

              for name in [ "Dead Scarred Wolf"; "Old Grey Wolf"; "Shambling Corpse"; "Dead Sailor" ] do
                  Expect.isOk (Decide.decide roundCtx killed (npc name (Some "wolf"))) name
          }

          test "a body under a part of the dead one's name is no new foe (it rose as a zombie)" {
              for name in [ "Dead Wolf"; "Body of the Wolf"; "Fallen Grey" ] do
                  Expect.isError (Decide.decide roundCtx killed (npc name (Some "zombie"))) name

              // "Drowned Corpse" beside a dead "Drowned Hand" was a new monster.
              for name in [ "Grey Corpse"; "Dead Wolf Rider"; "Dead" ] do
                  Expect.isOk (Decide.decide roundCtx killed (npc name (Some "zombie"))) name
          }

          test "the body of a named person who is here alive is refused (#588)" {
              for name in [ "Dead Old Tam"; "Old Tam's Body"; "Corpse of Old Tam" ] do
                  Expect.isError (Decide.decide (ctx [ 4 ]) world (npc name (Some "commoner"))) name

              for name in [ "Dead Sailor"; "Old Tom"; "Body of Kaelen" ] do
                  Expect.isOk (Decide.decide (ctx [ 4 ]) world (npc name (Some "commoner"))) name
          }

          test "off a round page a dead name may be reused (the Recreations metric's rule)" {
              Expect.isOk (Decide.decide (ctx [ 4 ]) killed recreate) "calm page: allowed"
          }

          test "a different name, or a body elsewhere, is no re-creation" {
              Expect.isOk (Decide.decide roundCtx killed (npc "Scarred Wolf" (Some "wolf"))) "other name"

              let elsewhere = Evolve.fold killed [ CharacterMoved(greyId, LocationId "ledge-cave") ]
              Expect.isOk (Decide.decide roundCtx elsewhere recreate) "the body is in another place"
          }

          test "a round page does not destroy the party's worn gear, a pack's contents or a held sword" {
              let gear = World.itemsHeldBy bramId arena
              Expect.isNonEmpty gear "Bram has gear"

              for item in gear do
                  Expect.isError
                      (Decide.decide roundCtx arena (DestroyItem(item.Id, "The wolf is dead.")))
                      $"{item.Name} stays"
          }

          test "the same op is allowed off a round page, and a round page may destroy a foe's or the ground's item" {
              let armour =
                  World.itemsHeldBy bramId arena
                  |> List.find (fun item ->
                      match item.Kind with
                      | Armor _ -> true
                      | _ -> false)

              Expect.isOk (Decide.decide (ctx [ 4 ]) arena (DestroyItem(armour.Id, "rusted through"))) "calm page"

              let foeItem, _ =
                  apply
                      arena
                      [ CreateItem
                            { Name = "Torch"
                              Description = "a torch"
                              Category = ItemCategory.Gear
                              SrdKey = None
                              Worth = None
                              Destination = Destination "grey-wolf"
                              Quantity = 1 } ]

              Expect.isOk (Decide.decide roundCtx foeItem (DestroyItem(ItemId "torch", "burns out"))) "a foe's"
          } ]

[<Tests>]
let tests =
    testList
        "round pages"
        [ startTests
          roundTests
          endTests
          fleeTests
          endingTests
          ambushTests
          contestTests
          turnTests
          guardTests ]
