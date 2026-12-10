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
      ChapterTitle = None
      Chronicle = None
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
    Combat.playRound seed 3 current foes [] actions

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
              Expect.equal (Combat.partyAttacks 7UL 3 arena [ miraStrikes wolfId "wolf" ]) [ wolfId ] "the wolf"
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
                  [ tamId ]
                  "named"

              Expect.equal
                  (Combat.startingFoes arena [ tamId ])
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

              Expect.hasLength (Combat.startingFoes crowd [ wolfId ]) 6 "two members and six foes"
              Expect.equal (Combat.startingFoes crowd [ wolfId ]).Head (wolfId, Close) "the attacked first"
          }

          test "no fight and no foes: no round to play" {
              Expect.isNone (Combat.playRound 7UL 3 arena [] [] [ miraStrikes wolfId "wolf" ]) "nothing to play"
          } ]

let roundTests =
    testList
        "a round page"
        [ test "round 1: the fight begins, initiative first, every combatant in initiative order" {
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
                  let two = Combat.playRound 11UL 4 after [] one.Orders [] |> Option.get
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

          test "every foe down: the fight is won, with code's XP once" {
              let play = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              let beaten = play.Outcome.World |> kill wolfId |> kill greyId
              let closing = Combat.close beaten
              Expect.equal closing.Head (FightEnded FightEnd.Won) "won"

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
              Expect.equal (Combat.close fallen) [ FightEnded FightEnd.PartyFell ] "party fell"
          }

          test "a foe who is no longer hostile is out of the fight" {
              let play = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get

              let calm =
                  Evolve.fold
                      (play.Outcome.World |> fresh miraId |> kill wolfId)
                      [ AttitudeChanged(greyId, Indifferent) ]

              Expect.equal (Combat.close calm).Head (FightEnded FightEnd.Won) "won"
          }

          test "a foe alive and hostile somewhere else: the fight ends Routed, with no XP" {
              let play = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              let elsewhere = play.Outcome.World |> fresh miraId |> kill wolfId

              let gone = Evolve.fold elsewhere [ CharacterMoved(greyId, LocationId "ledge-cave") ]

              Expect.equal (Combat.close gone) [ FightEnded FightEnd.Routed ] "routed, no XP"
          }

          test "a party that moves off is not a won fight" {
              let play = roundOne 11UL arena [ miraStrikes wolfId "wolf" ] |> Option.get
              let standing = play.Outcome.World |> fresh wolfId |> fresh greyId |> fresh miraId |> fresh bramId
              let moved = Evolve.fold standing [ PartyMoved(LocationId "ledge-cave", standing.Party) ]
              Expect.equal (Combat.close moved) [ FightEnded FightEnd.Routed ] "never Won, never XP"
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
    Combat.playRound seed 4 next [] first.Orders orders |> Option.get

let private flees actor = act actor "runs for the cave" (Flee cave)

let fleeTests =
    testList
        "the party flees (#99, §3.2, #109)"
        [ property
              "everyone flees by one way: opportunity attacks, then the party moves and the fight ends Fled, with no XP"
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

                  Expect.isEmpty
                      (play.Outcome.Events
                       |> List.filter (function
                           | XpGained _ -> true
                           | _ -> false))
                      "no XP"

                  if standing then
                      Expect.equal
                          (play.Outcome.Events |> List.rev |> List.take 2 |> List.rev)
                          [ PartyMoved(cave, world.Party); FightEnded FightEnd.Fled ]
                          "the party leaves; Fled"

                      Expect.equal world.PartyLocation cave "the party is at the cave"
                      Expect.isNone world.Combat "the fight is over"
                      // The wolf was Close: its own attack, then one as the party leaves its reach.
                      Expect.equal (attacksBy wolfId) 2 "turn plus opportunity attack"
                  else
                      Expect.isSome world.Combat "nobody stands to leave: close decides (PartyFell)")

          test "one member flees while another fights: the flee is refused and the fight goes on" {
              let play = roundTwo 11UL [ flees miraId; act bramId "Bram guards" (Dodge "guards") ]

              Expect.contains
                  play.Outcome.Rolls
                  (Refused(miraId, "the party leaves together, by one way out"))
                  "refused"

              Expect.isSome play.Outcome.World.Combat "the fight goes on"
              Expect.equal play.Outcome.World.PartyLocation arena.PartyLocation "nobody moved"
          }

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

[<Tests>]
let tests = testList "round pages" [ startTests; roundTests; endTests; fleeTests ]
