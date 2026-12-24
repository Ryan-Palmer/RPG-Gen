/// Foe AI in code (#100): temperaments as stat-block data, the weighted seeded pick of a foe's target, morale by rule,
/// and determinism.
module RPGGen.Core.Tests.FoeAiTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Srd
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private greyId = CharacterId "grey-wolf"
let private banditId = CharacterId "bandit"
let private captainId = CharacterId "bandit-captain"
let private guardId = CharacterId "guard"
let private zombieId = CharacterId "zombie"
let private ogreId = CharacterId "ogre"
let private cave = LocationId "ledge-cave"

/// The fixture plus a second wolf, a bandit, a bandit captain, a guard, a zombie and an ogre, every one Hostile.
let private arena =
    let built, _ =
        apply
            world
            [ npc "Grey Wolf" (Some "wolf")
              npc "Bandit" (Some "bandit")
              npc "Bandit Captain" (Some "bandit-captain")
              npc "Guard" (Some "guard")
              npc "Zombie" (Some "zombie")
              npc "Ogre" (Some "ogre") ]

    Evolve.fold
        built
        ([ wolfId; greyId; banditId; captainId; guardId; zombieId; ogreId ]
         |> List.map (fun id -> AttitudeChanged(id, Hostile)))

let private update id (change: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

let private withHp id hp =
    update id (fun character ->
        { character with
            Hp = { character.Hp with Current = hp } })

let private downed id =
    update id (fun character ->
        { character with
            Life = Down
            Hp = { character.Hp with Current = 0 }
            Conditions = Map [ Unconscious, None; Prone, None ] })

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

/// A stream that fails if it is drawn from.
let private noDraw: Rng = { Next = fun _ -> failtest "no draw expected" }

/// The page's real streams, as `playRoundWith` builds them.
let private seeded (seed: uint64) (current: World) = Initiative.streams seed 4 (combatOf current)

let private targetOf (order: PlannedAction) =
    match order.Kind with
    | Attack(target, _) -> Some target
    | _ -> None

let private choices seed (current: World) lastRound =
    FoeAi.foeOrders None (seeded seed current) current (combatOf current) lastRound []
    |> List.map (fun order -> order.Actor, targetOf order)

/// How often each target is picked for this foe over seeds 1..400.
let private tally (foeId: CharacterId) (current: World) lastRound =
    [ 1UL .. 400UL ]
    |> List.choose (fun seed -> choices seed current lastRound |> List.tryFind (fst >> (=) foeId) |> Option.bind snd)
    |> List.countBy id
    |> Map.ofList

let private count (tallied: Map<CharacterId, int>) id = tallied.TryFind id |> Option.defaultValue 0

let private struck actor target : PlannedAction =
    { Actor = actor
      Intent = "strikes"
      Kind = Attack(target, None) }

// ---------- data ----------

let private dataTests =
    testList
        "temperaments as stat-block data (#100)"
        [ test "every stat block on offer has the temperament its creature fights with" {
              let expected =
                  [ "commoner", Cowardly
                    "bandit", Cowardly
                    "bandit-captain", Cruel
                    "cultist", Cruel
                    "goblin-warrior", Cowardly
                    "guard", Disciplined
                    "noble", Cowardly
                    "priest-acolyte", Disciplined
                    "scout", Disciplined
                    "skeleton", Mindless
                    "zombie", Mindless
                    "ogre", Cruel
                    "brown-bear", Pack
                    "giant-rat", Pack
                    "wolf", Pack ]

              Expect.equal
                  (offeredBlocks |> List.map (fun block -> block.Key, block.Temperament))
                  expected
                  "one per block, in the data's order"
          }

          test "no stat block, or one no block has: Disciplined (code's plain spread)" {
              Expect.equal (Srd.temperament None) Disciplined "none"
              Expect.equal (Srd.temperament (Some "dragon")) Disciplined "unknown"
              Expect.equal (FoeAi.temperamentOf arena miraId) Disciplined "a PC"
              Expect.equal (FoeAi.temperamentOf arena wolfId) Pack "the wolf"
          } ]

// ---------- the pick ----------

let private pickTests =
    testList
        "the weighted seeded pick (#100)"
        [ test "one option, or none: no draw" {
              Expect.equal (Tactics.pick noDraw [ 3, "only" ]) (Some "only") "one"
              Expect.equal (Tactics.pick noDraw [ 0, "never"; 2, "only" ]) (Some "only") "weight 0 is no option"
              Expect.equal (Tactics.pick noDraw ([]: (int * string) list)) None "none"
          }

          test "an option is picked by its share of the weight" {
              let picks =
                  [ 1..3 ]
                  |> List.map (fun roll -> Tactics.pick (Rng.fixedRolls [ roll ]) [ 2, "a"; 0, "never"; 1, "b" ])

              Expect.equal picks [ Some "a"; Some "a"; Some "b" ] "rolls 1-2 of 3: a; 3: b"
          }

          test "the weights by temperament" {
              let plain =
                  { Id = miraId
                    Down = false
                    Weakest = false
                    StruckMe = false
                    Spread = false }

              let cases =
                  [ Mindless, plain, 1
                    Mindless, { plain with StruckMe = true }, 3
                    Pack, { plain with Weakest = true }, 3
                    Pack, plain, 1
                    Cowardly, { plain with Weakest = true }, 4
                    Cowardly,
                    { plain with
                        Weakest = true
                        StruckMe = true },
                    1
                    Cowardly, plain, 2
                    Disciplined, { plain with Spread = true }, 3
                    Disciplined, plain, 1
                    Cruel, { plain with Weakest = true }, 3
                    Cruel, { plain with Down = true }, 1 ]

              for temperament, candidate, weight in cases do
                  Expect.equal (Tactics.weight temperament candidate) weight $"{temperament} {candidate}"

              for temperament in [ Mindless; Pack; Cowardly; Disciplined ] do
                  Expect.equal
                      (Tactics.weight temperament { plain with Down = true })
                      0
                      $"{temperament}: never the fallen"
          } ]

// ---------- targets by temperament ----------

let private targetTests =
    testList
        "a foe's target by temperament (#100)"
        [ test "Pack: the wolves gang up on one member, the weakest more often" {
              let current =
                  arena
                  |> withHp miraId 4
                  |> fighting [ party miraId 20; party bramId 15; foe wolfId 10 Close; foe greyId 5 Close ]

              for seed in 1UL .. 100UL do
                  let picked = choices seed current [] |> Map.ofList
                  Expect.equal picked[greyId] picked[wolfId] $"seed {seed}: one target for the pack"

              let tallied = tally wolfId current []
              Expect.isGreaterThan (count tallied miraId) (count tallied bramId) "Mira, the weakest, more often"
              Expect.isGreaterThan (count tallied bramId) 0 "but not always"
          }

          test "Mindless: the zombie goes for whoever struck it, more often" {
              let current = arena |> fighting [ party miraId 20; party bramId 15; foe zombieId 10 Close ]

              let tallied = tally zombieId current [ struck bramId zombieId ]
              Expect.isGreaterThan (count tallied bramId) (count tallied miraId) "Bram struck it"
              Expect.isGreaterThan (count tallied miraId) 0 "but not always"
          }

          test "Cowardly: the bandit goes for the weakest, and shies from whoever struck it" {
              let current =
                  arena |> withHp bramId 3 |> fighting [ party miraId 20; party bramId 15; foe banditId 10 Close ]

              let tallied = tally banditId current []
              Expect.isGreaterThan (count tallied bramId) (count tallied miraId) "Bram, the weakest"

              let shy = tally banditId current [ struck bramId banditId ]
              Expect.isGreaterThan (count shy miraId) (count shy bramId) "the weakest struck it: Mira more often"
          }

          test "Disciplined: guards mostly keep code's spread" {
              let current =
                  arena |> fighting [ party miraId 20; party bramId 15; foe guardId 10 Close ] |> withHp miraId 4

              // Spread (#118): nobody is assigned yet, so the lowest HP: Mira.
              let tallied = tally guardId current []

              Expect.isGreaterThan
                  (count tallied miraId)
                  (2 * count tallied bramId)
                  "Mira, the spread pick, about 3 in 4"

              Expect.isGreaterThan (count tallied bramId) 0 "but not always"
          }

          test "Cruel: an ogre may strike a downed member while another stands; no other temperament does" {
              let current =
                  arena
                  |> downed bramId
                  |> fighting [ party miraId 20; party bramId 15; foe ogreId 10 Close; foe guardId 5 Close ]

              let ogre = tally ogreId current []
              Expect.isGreaterThan (count ogre bramId) 0 "the ogre goes for the fallen Bram sometimes"
              Expect.isGreaterThan (count ogre miraId) (count ogre bramId) "but the one standing more often"
              Expect.equal (count (tally guardId current []) bramId) 0 "the guard never"

              let alone = current |> downed miraId
              Expect.isEmpty (choices 1UL alone []) "nobody stands: no foe chooses (the fight is over)"
          }

          test "Cruel: the strike on the downed member is played, not swapped (no fallback)" {
              let current =
                  arena |> downed bramId |> fighting [ party miraId 20; party bramId 15; foe ogreId 10 Close ]

              let order =
                  { Actor = ogreId
                    Intent = "the ogre strikes at the fallen Bram"
                    Kind = Attack(bramId, None) }

              let outcome =
                  Round.round (dice [ miraId, [ 10 ]; bramId, [ 10 ]; ogreId, [ 15; 4 ] ]) Set.empty current [ order ]

              Expect.isEmpty outcome.Fallbacks "no fallback"

              Expect.isTrue
                  (outcome.Rolls
                   |> List.exists (function
                       | Attacked(attacker, target, _, _, _, _, _, _) -> attacker = ogreId && target = bramId
                       | _ -> false))
                  "the ogre strikes Bram"

              let guardOrder = { order with Actor = guardId }

              let guarded =
                  current
                  |> fighting [ party miraId 20; party bramId 15; foe guardId 10 Close ]
                  |> fun fight ->
                      Round.round
                          (dice [ miraId, [ 10 ]; bramId, [ 10 ]; guardId, [ 15; 4 ] ])
                          Set.empty
                          fight
                          [ guardOrder ]

              Expect.equal guarded.Fallbacks [ guardId ] "a guard is turned to a standing member"
          }

          test "a foe with an order, or one that cannot act, does not choose" {
              let current =
                  arena |> fighting [ party miraId 20; party bramId 15; foe wolfId 10 Close; foe greyId 5 Close ]

              let given = struck wolfId bramId

              let chosen = FoeAi.foeOrders None (seeded 1UL current) current (combatOf current) [] [ given ]
              Expect.equal (chosen |> List.map _.Actor) [ greyId ] "only the grey wolf chooses"
          } ]

// ---------- morale ----------

/// A bandit and its captain against Mira and Bram, the bandit at the given zone.
let private bandits zone =
    arena |> fighting [ party miraId 20; party bramId 15; foe banditId 10 zone; foe captainId 5 Close ]

let private hurt id hp (current: World) = withHp id hp current

let private moraleTests =
    testList
        "morale (#100)"
        [ test "who checks: Mindless never; Disciplined only when its leader falls; the rest when bloodied too" {
              for temperament, bloodied, leaderFell, checks in
                  [ Mindless, true, true, false
                    Disciplined, true, false, false
                    Disciplined, false, true, true
                    Pack, true, false, true
                    Cowardly, false, true, true
                    Cruel, true, false, true
                    Cowardly, false, false, false ] do
                  Expect.equal
                      (Tactics.checksMorale temperament bloodied leaderFell)
                      checks
                      $"{temperament} bloodied {bloodied} leader fell {leaderFell}"
          }

          test "the leader: the foe with strictly the most stat-block XP" {
              Expect.equal (FoeAi.leader (bandits Close) (combatOf (bandits Close))) (Some captainId) "the captain"

              let wolves = arena |> fighting [ party miraId 20; foe wolfId 10 Close; foe greyId 5 Close ]
              Expect.isNone (FoeAi.leader wolves (combatOf wolves)) "a tie: no leader"

              let alone = arena |> fighting [ party miraId 20; foe captainId 5 Close ]
              Expect.isNone (FoeAi.leader alone (combatOf alone)) "one foe: no leader"
          }

          test "a cowardly bandit bloodied out of reach fails its save and flees the place" {
              let before = bandits Near
              let after = before |> hurt banditId 5 // 11 HP: half or fewer

              let rolls, events = FoeAi.moraleWith None (dice [ banditId, [ 2 ] ]) [] before after

              match rolls with
              | [ Checked(who, SavingThrow Wisdom, 10, _, false) ] -> Expect.equal who banditId "the bandit's save"
              | other -> failtestf "one failed Wisdom save, got %A" other

              Expect.equal events [ CombatantLeft(banditId, LeftHow.Fled); CharacterMoved(banditId, cave) ] "flees"

              let fled = Evolve.fold after events
              Expect.isEmpty (Invariants.check after fled) "a sound world"
              Expect.equal fled.Characters[banditId].Location cave "gone to the cave"
          }

          test "in reach, a cowardly foe yields 2 times in 3 and runs otherwise" {
              let before = bandits Close
              let after = before |> hurt banditId 5

              let _, yielded = FoeAi.moraleWith None (dice [ banditId, [ 2; 1 ] ]) [] before after
              Expect.equal yielded [ AttitudeChanged(banditId, Indifferent) ] "a 1 or 2 of 3: yields"

              let _, ran = FoeAi.moraleWith None (dice [ banditId, [ 2; 3 ] ]) [] before after
              Expect.equal ran [ CombatantLeft(banditId, LeftHow.Fled); CharacterMoved(banditId, cave) ] "a 3: runs"
          }

          test "no morale once the party has fallen (#159): the fight ends PartyFell and the dying are stabilised" {
              // One bandit (11 HP) Close against Mira alone: this round it drops from 7 to 4 HP and downs her.
              let before = arena |> fighting [ party miraId 20; foe banditId 10 Close ] |> hurt banditId 7
              let after = before |> hurt banditId 4 |> downed miraId

              let rolls, events = FoeAi.moraleWith None (fun _ -> noDraw) [] before after
              Expect.isEmpty rolls "no save"
              Expect.isEmpty events "the bandit neither yields nor flees"

              match Combat.close after with
              | [ DeathSaveRolled(who, _); SecondsPassed _; FightEnded FightEnd.PartyFell ] -> // the round reaches the clock (#142)
                  Expect.equal who miraId "Mira is stabilised"
              | other -> failtestf "PartyFell with Mira stabilised, got %A" other

              let rolls, _ = FoeAi.moraleWith None (dice [ banditId, [ 2; 1 ] ]) [] before (before |> hurt banditId 4)
              Expect.equal rolls.Length 1 "with Mira standing, the same blow still asks for a save"
          }

          test "a passed save changes nothing; a foe bloodied before the round is not asked again" {
              let before = bandits Near
              let after = before |> hurt banditId 5

              let rolls, events = FoeAi.moraleWith None (dice [ banditId, [ 20 ] ]) [] before after
              Expect.equal rolls.Length 1 "one save"
              Expect.isEmpty events "it holds"

              let rolls, events = FoeAi.moraleWith None (dice [ banditId, [ 1 ] ]) [] after (after |> hurt banditId 4)
              Expect.isEmpty rolls "no trigger this round: no save"
              Expect.isEmpty events "nothing"
          }

          test "bloodied by difficulty (#154): Gentle at 3/4 of HP Max, Hard at 1/4, Normal and none at half" {
              Expect.equal (Tactics.bloodiedAt (Some StoryDifficulty.Gentle)) (3, 4) "gentle"
              Expect.equal (Tactics.bloodiedAt (Some StoryDifficulty.Normal)) (1, 2) "normal"
              Expect.equal (Tactics.bloodiedAt (Some StoryDifficulty.Hard)) (1, 4) "hard"
              Expect.equal (Tactics.bloodiedAt None) (1, 2) "none: the rule before #154"

              // 11 HP Max, which no share divides: the edge is at 8 (3/4), 5 (1/2) and 2 (1/4).
              let lowest share = [ 0..10 ] |> List.filter (fun now -> Tactics.crossed share 11 11 now) |> List.max

              Expect.equal (lowest (3, 4)) 8 "gentle: 8 of 11 or fewer"
              Expect.equal (lowest (1, 2)) 5 "normal: 5 of 11 or fewer"
              Expect.equal (lowest (1, 4)) 2 "hard: 2 of 11 or fewer"
              Expect.isFalse (Tactics.crossed (1, 2) 11 5 2) "already at or below before the round: no edge"
              Expect.isTrue (Tactics.crossed (1, 4) 11 5 2) "hard: the same blow crosses its own share"
          }

          test "a bandit's save by difficulty (#154): who checks at 8, 5 and 2 of 11 HP" {
              let saves difficulty hp =
                  let before = bandits Near

                  let rolls, _ =
                      FoeAi.moraleWith difficulty (dice [ banditId, [ 20 ] ]) [] before (before |> hurt banditId hp)

                  rolls.Length

              let gentle, normal, hard =
                  Some StoryDifficulty.Gentle, Some StoryDifficulty.Normal, Some StoryDifficulty.Hard

              Expect.equal
                  ([ gentle; normal; None; hard ] |> List.map (fun level -> saves level 8))
                  [ 1; 0; 0; 0 ]
                  "at 8"

              Expect.equal
                  ([ gentle; normal; None; hard ] |> List.map (fun level -> saves level 5))
                  [ 1; 1; 1; 0 ]
                  "at 5"

              Expect.equal
                  ([ gentle; normal; None; hard ] |> List.map (fun level -> saves level 2))
                  [ 1; 1; 1; 1 ]
                  "at 2"

              // `morale` is no difficulty: the same as Normal.
              let before = bandits Near
              let rolls, _ = FoeAi.moraleWith None (dice [ banditId, [ 20 ] ]) [] before (before |> hurt banditId 5)
              Expect.equal rolls.Length 1 "morale: half HP"
          }

          test "a hard foe bloodied at half before the round still checks when it drops to a quarter (#154)" {
              let before = bandits Near |> hurt banditId 5
              let after = before |> hurt banditId 2

              let rolls, events =
                  FoeAi.moraleWith (Some StoryDifficulty.Hard) (dice [ banditId, [ 2 ] ]) [] before after

              match rolls with
              | [ Checked(who, SavingThrow Wisdom, 10, _, false) ] ->
                  Expect.equal who banditId "the bandit's save, DC 10"
              | other -> failtestf "one failed Wisdom save, got %A" other

              Expect.equal events [ CombatantLeft(banditId, LeftHow.Fled); CharacterMoved(banditId, cave) ] "flees"

              let normal, _ = FoeAi.moraleWith (Some StoryDifficulty.Normal) (fun _ -> noDraw) [] before after
              Expect.isEmpty normal "normal: already bloodied before the round, no save"
          }

          test "the leader falls: the bandit and a guard check; the zombie never does" {
              let before =
                  arena
                  |> fighting
                      [ party miraId 20
                        foe banditId 10 Close
                        foe guardId 9 Close
                        foe zombieId 8 Close
                        foe captainId 5 Close ]

              let after = Evolve.fold before (Harm.damage before.Characters[captainId] 200 Slashing "a blade")

              let rolls, events = FoeAi.moraleWith None (dice [ banditId, [ 20 ]; guardId, [ 1 ] ]) [] before after

              Expect.equal
                  (rolls
                   |> List.choose (function
                       | Checked(who, _, _, _, _) -> Some who
                       | _ -> None))
                  [ banditId; guardId ]
                  "the bandit and the guard, in initiative order"

              Expect.equal events [ AttitudeChanged(guardId, Indifferent) ] "the guard yields; the bandit held"
          }

          test "a wolf with no way out fails its save and fights on" {
              let shut =
                  { arena with
                      Locations =
                          arena.Locations.Change(
                              arena.PartyLocation,
                              Option.map (fun location -> { location with Exits = [] })
                          ) }

              let before = shut |> fighting [ party miraId 20; foe wolfId 10 Close ]
              let after = before |> hurt wolfId 3

              let rolls, events = FoeAi.moraleWith None (dice [ wolfId, [ 1 ] ]) [] before after
              Expect.equal rolls.Length 1 "it checks"
              Expect.isEmpty events "and stays"
          }

          test "fight XP (#136): won pays every foe in the order; a rout pays the foes that fled; mixed pays both" {
              let before = bandits Near

              let gained (events: Event list) =
                  events
                  |> List.choose (function
                      | XpGained(_, amount) -> Some amount
                      | _ -> None)

              let each (foes: CharacterId list) = Xp.fightXpEach before foes

              let bothDown =
                  Evolve.fold
                      before
                      (Harm.damage before.Characters[banditId] 200 Slashing "a blade"
                       @ Harm.damage before.Characters[captainId] 200 Slashing "a blade")

              match Combat.close bothDown with
              | SecondsPassed _ :: FightEnded FightEnd.Won :: xp ->
                  Expect.equal (gained xp |> List.distinct) [ each [ banditId; captainId ] ] "won: both foes"
              | other -> failtestf "Won, got %A" other

              let allFled =
                  Evolve.fold
                      before
                      [ CombatantLeft(banditId, LeftHow.Fled)
                        CharacterMoved(banditId, cave)
                        CombatantLeft(captainId, LeftHow.Fled)
                        CharacterMoved(captainId, cave) ]

              Expect.equal (combatOf allFled).Fled (Some [ banditId; captainId ]) "the record keeps who fled"

              match Combat.close allFled with
              | SecondsPassed _ :: FightEnded FightEnd.Routed :: xp ->
                  Expect.equal (gained xp |> List.distinct) [ each [ banditId; captainId ] ] "routed: the fled foes"
              | other -> failtestf "Routed, got %A" other

              // A foe that only moved elsewhere (not fled) still pays nothing on a rout.
              let fledAndMoved =
                  Evolve.fold
                      before
                      [ CombatantLeft(banditId, LeftHow.Fled)
                        CharacterMoved(banditId, cave)
                        CharacterMoved(captainId, cave) ]

              match Combat.close fledAndMoved with
              | SecondsPassed _ :: FightEnded FightEnd.Routed :: xp ->
                  Expect.equal (gained xp |> List.distinct) [ each [ banditId ] ] "routed: only the foe that fled"
              | other -> failtestf "Routed, got %A" other

              let oneFled =
                  Evolve.fold
                      before
                      ([ CombatantLeft(banditId, LeftHow.Fled); CharacterMoved(banditId, cave) ]
                       @ Harm.damage before.Characters[captainId] 200 Slashing "a blade")

              match Combat.close oneFled with
              | SecondsPassed _ :: FightEnded FightEnd.Won :: xp ->
                  Expect.isGreaterThan (each [ banditId; captainId ]) (each [ captainId ]) "the bandit is worth XP"
                  Expect.equal (gained xp |> List.distinct) [ each [ banditId; captainId ] ] "mixed: killed and fled"
              | other -> failtestf "Won, got %A" other
          } ]

// ---------- whole fights ----------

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
      EndsOn = None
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

/// The record of one fight played by `playRoundWith` and `close` alone: each page's broken invariants, every event, and
/// the ending (None if it ran past 12 rounds).
type private Fought =
    { Broken: string list
      Events: Event list
      Ending: FightEnd option }

/// Play a fight against two bandits and their captain to its end: Mira and Bram get code's defaults every round.
[<TailCall>]
let rec private fight seed (page: int) (current: World) (foes: (CharacterId * Zone) list) lastRound (fought: Fought) =
    // Mira and Bram strike the first foe still standing and Hostile here (the first foe named on round 1).
    let target =
        current.Combat
        |> Option.map (fun combat ->
            combat.Order |> List.filter (fun combatant -> combatant.Side = FoeSide) |> List.map _.Id)
        |> Option.defaultValue (foes |> List.map fst)
        |> List.tryFind (fun id ->
            current.Characters.TryFind id
            |> Option.exists (fun foe ->
                foe.Life = Alive && foe.Attitude = Hostile && foe.Location = current.PartyLocation))

    let strikes =
        match target with
        | Some id ->
            [ miraId; bramId ]
            |> List.map (fun partyMember ->
                { Actor = partyMember
                  Intent = "strikes"
                  Kind =
                    Attack(
                        id,
                        World.itemsHeldBy partyMember current |> List.tryFind _.Kind.IsWeapon |> Option.map _.Id
                    ) })
        | None -> []

    match Combat.playRoundWith None seed page current foes lastRound strikes with
    | None -> fought
    | Some play ->
        let record = pageOf page play
        let closing = Combat.close play.Outcome.World
        let after = Evolve.fold play.Outcome.World closing

        let fought =
            { Broken =
                fought.Broken
                @ Invariants.check current after
                @ Invariants.checkPage
                    current
                    { record with
                        Events = record.Events @ closing }
              Events = fought.Events @ play.Outcome.Events @ closing
              Ending =
                closing
                |> List.tryPick (function
                    | FightEnded ending -> Some ending
                    | _ -> None) }

        if fought.Ending.IsSome || page > 14 then
            fought
        else
            fight seed (page + 1) after [] play.Orders fought

let private wholeFightTests =
    testList
        "foe AI: whole fights (#100)"
        [ test "fights played by code keep every invariant; some foes break and run or yield" {
              let built, _ = apply arena [ npc "Bandit Two" (Some "bandit") ]
              let twoId = CharacterId "bandit-two"
              let current = Evolve.fold built [ AttitudeChanged(twoId, Hostile) ]
              let foes = [ banditId, Close; twoId, Near; captainId, Near ]

              let fights =
                  [ 1UL .. 40UL ]
                  |> List.map (fun seed ->
                      fight
                          seed
                          3
                          current
                          foes
                          []
                          { Broken = []
                            Events = []
                            Ending = None })

              for index, fought in List.indexed fights do
                  Expect.isEmpty fought.Broken $"seed {index + 1}: every page sound"

              let broke =
                  fights
                  |> List.sumBy (fun fought ->
                      fought.Events
                      |> List.filter (function
                          | CombatantLeft _ -> true
                          | AttitudeChanged(who, Indifferent) -> List.contains who [ banditId; twoId; captainId ]
                          | _ -> false)
                      |> List.length)

              Expect.isGreaterThan broke 0 "some bandit breaks in 40 fights"

              for fought in fights do
                  let fled =
                      fought.Events
                      |> List.choose (function
                          | CombatantLeft(who, LeftHow.Fled) -> Some who
                          | _ -> None)

                  match fought.Ending with
                  | Some FightEnd.Routed ->
                      Expect.equal (List.sort fled) (List.sort [ banditId; twoId; captainId ]) "routed: all fled"

                      Expect.isTrue
                          (fought.Events |> List.exists _.IsXpGained)
                          "a rout pays for the foes that fled (#136)"
                  | _ -> ()
          } ]

// ---------- determinism ----------

let private determinismTests =
    testList
        "foe AI: replays and variety (#100)"
        [ test "the same seed and page give the same round; other seeds give other fights" {
              let current =
                  arena
                  |> fighting
                      [ party miraId 20
                        party bramId 15
                        foe banditId 10 Close
                        foe ogreId 9 Close
                        foe zombieId 8 Close ]

              let play seed = Combat.playRoundWith None seed 4 current [] [] [] |> Option.get

              let first = play 7UL
              Expect.equal (play 7UL) first "a replay is identical"

              let sequences =
                  [ 1UL .. 20UL ]
                  |> List.map (fun seed -> (play seed).Orders |> List.map (fun order -> order.Actor, targetOf order))
                  |> List.distinct

              Expect.isGreaterThan sequences.Length 1 "two fights with the same foes do not all play the same"
          }

          test "a foe's choice draws only from its own stream" {
              let current = arena |> fighting [ party miraId 20; party bramId 15; foe banditId 10 Close ]

              // Every other stream fails if drawn from.
              let streamOf id = if id = banditId then Rng.fixedRolls [ 1 ] else noDraw

              let chosen = FoeAi.foeOrders None streamOf current (combatOf current) [] []
              Expect.equal (chosen |> List.map _.Actor) [ banditId ] "the bandit chose, alone on its stream"
          }

          test "the wolves of one pack draw once between them" {
              let current =
                  arena |> fighting [ party miraId 20; party bramId 15; foe wolfId 10 Close; foe greyId 5 Close ]

              let streamOf id = if id = wolfId then Rng.fixedRolls [ 1 ] else noDraw

              let chosen = FoeAi.foeOrders None streamOf current (combatOf current) [] []
              Expect.equal (chosen |> List.map targetOf |> List.distinct |> List.length) 1 "one target"
          } ]

[<Tests>]
let tests =
    testList "foe AI" [ dataTests; pickTests; targetTests; moraleTests; wholeFightTests; determinismTests ]
