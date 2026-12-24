/// The young white dragon's breath (#407, docs/design/dragon-breath.md).
module RPGGen.Core.Tests.DragonBreathTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private dragonId = CharacterId "young-white-dragon"
let private wolfId = CharacterId "wolf"
let private hard = Some StoryDifficulty.Hard
let private normal = Some StoryDifficulty.Normal

let private change id (alter: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map alter) }

let private withHp id hp =
    change id (fun character ->
        { character with
            Hp = { Current = hp; Max = hp; Temp = 0 } })

let private felled id = change id (fun character -> { character with Life = Down })

/// A dragon, a wolf, and two heroes who can live through one breath.
let private lair =
    let built, _ = apply world [ npc "Young White Dragon" (Some "young-white-dragon") ]

    Evolve.fold built [ AttitudeChanged(dragonId, Hostile); AttitudeChanged(wolfId, Hostile) ]
    |> withHp miraId 100
    |> withHp bramId 100

/// The fight at this round, with the dragon in this zone; it acts first.
let private fightWith others round zone (current: World) =
    let combatant side initiative zone id =
        { Id = id
          Side = side
          Initiative = initiative
          Zone = zone }

    Evolve.fold
        current
        [ FightBegan
              { Round = round
                Order =
                  combatant FoeSide 20 (Some zone) dragonId
                  :: (others |> List.map (combatant FoeSide 15 (Some Close)))
                  @ ([ miraId; bramId ] |> List.map (combatant PartySide 5 None))
                Timers = []
                StartedOnPage = 3
                Fled = None
                Edges = None } ]

let private fight round zone current = fightWith [] round zone current

let private combatOf (current: World) =
    current.Combat |> Option.defaultWith (fun () -> failtest "a fight is in progress")

/// A pool after a breath, and after it came back.
let private pool current : Resource =
    { Current = current
      Max = 1
      Recharge = Never }

let private spent current = Evolve.fold current [ ResourceGranted(dragonId, Srd.BreathPool, pool 0) ]

/// The page before showed the breath coming (#443).
let private drawn current = Evolve.fold current [ ResourceGranted(dragonId, Srd.BreathSign, pool 1) ]

let private isDrawn (current: World) =
    current.Characters[dragonId].Resources.TryFind Srd.BreathSign
    |> Option.exists (fun sign -> sign.Current = 1)

/// Whether these events show a breath coming.
let private shows events =
    events
    |> List.exists (function
        | ResourceGranted(_, Srd.BreathSign, _) -> true
        | _ -> false)

let private poolOf (current: World) =
    current.Characters[dragonId].Resources.TryFind Srd.BreathPool |> Option.map _.Current

/// What the dragon does at this difficulty, as a word, when the page before showed its breath coming.
let private chosenAt difficulty (undrawn: World) =
    let current = drawn undrawn

    FoeAi.foeOrders difficulty (fun _ -> Rng.fixedRolls [ 1 ]) current (combatOf current) [] []
    |> List.tryFind (fun order -> order.Actor = dragonId)
    |> Option.map (fun order ->
        match order.Kind with
        | Breathe breath -> breath
        | Attack _ -> "claws"
        | other -> failtestf "unexpected %A" other)

let private chosen = chosenAt hard

let private dodge id : PlannedAction =
    { Actor = id
      Intent = "keeps on guard"
      Kind = Dodge "on guard" }

let private breath: PlannedAction =
    { Actor = dragonId
      Intent = "breathes"
      Kind = Breathe "Cold Breath" }

/// Nine dice of 5: 45 damage; then the saves' dice.
let private nineFives = List.replicate 9 5

let private breathe difficulty saves (current: World) =
    Round.roundWith difficulty (fun _ -> Rng.fixedRolls (nineFives @ saves)) Set.empty current [ breath ]

let private harms events =
    events
    |> List.choose (function
        | Damaged(who, amount, damageType, _, _) -> Some(who, amount, damageType)
        | _ -> None)

let private saves (outcome: RoundOutcome) =
    outcome.Rolls
    |> List.choose (function
        | Checked(who, SavingThrow Constitution, 15, _, held) -> Some(who, held)
        | _ -> None)

[<Tests>]
let data =
    test "only the young white dragon breathes, as the SRD's block says" {
        Expect.equal
            (Srd.statBlocks
             |> List.choose (fun block -> block.Breath |> Option.map (fun breath -> block.Key, breath)))
            [ "young-white-dragon",
              { Name = "Cold Breath"
                Save = Constitution
                Dc = 15
                Damage = Dice.d 9 8
                DamageType = Cold
                RechargesOn = 5 } ]
            "Constitution, DC 15, 9d8 Cold, 5 to 6"
    }

[<Tests>]
let choice =
    testList
        "when a dragon breathes (#407)"
        [ test "it breathes at Normal and at Hard; at Gentle and without a difficulty it claws" {
              for difficulty in [ normal; hard ] do
                  Expect.equal (lair |> fight 1 Close |> chosenAt difficulty) (Some "Cold Breath") $"{difficulty}"

              for difficulty in [ None; Some StoryDifficulty.Gentle ] do
                  let current = lair |> fight 1 Close
                  Expect.equal (chosenAt difficulty current) (Some "claws") $"{difficulty}"

                  for page in [ 1; 2 ] do
                      let played = Combat.playRoundWith difficulty 11UL page current [] [] [] |> Option.get
                      Expect.isFalse (shows played.Outcome.Events) $"{difficulty}, page {page}: nothing is shown"
          }

          test "nothing that the page before did not show: it claws" {
              for round in [ 1; 2; 7 ] do
                  let current = lair |> fight round Close
                  let orders = FoeAi.foeOrders hard (fun _ -> Rng.fixedRolls [ 1 ]) current (combatOf current) [] []
                  Expect.all orders _.Kind.IsAttack $"round {round}"
          }

          test "with two heroes standing it breathes, early or late, Close or Near" {
              for round in [ 1; 2; 7 ] do
                  for zone in [ Close; Near ] do
                      Expect.equal (lair |> fight round zone |> chosen) (Some "Cold Breath") $"round {round}, {zone}"
          }

          test "a hero alone is breathed on in rounds 1 and 2 only" {
              let alone round = lair |> felled bramId |> fight round Close |> chosen
              Expect.equal ([ 1; 2; 3 ] |> List.map alone) [ Some "Cold Breath"; Some "Cold Breath"; Some "claws" ] ""
          }

          test "it claws while its breath is spent, and from Far off it comes nearer" {
              Expect.equal (lair |> spent |> fight 1 Close |> chosen) (Some "claws") "spent"
              Expect.equal (lair |> fight 1 Far |> chosen) (Some "claws") "Far: an attack closes in"
          }

          test "the choice draws no die, and a wolf beside the dragon chooses with its own" {
              let current = lair |> fightWith [ wolfId ] 1 Close |> drawn

              let streams id =
                  if id = dragonId then { Next = fun _ -> failtest "the dragon drew a die" } else Rng.fixedRolls [ 1 ]

              let orders = FoeAi.foeOrders hard streams current (combatOf current) [] []
              Expect.equal (orders |> List.map _.Kind.IsBreathe) [ true; false ] "the dragon, then the wolf"
          } ]

[<Tests>]
let played =
    testList
        "what a breath does (#407)"
        [ test "one roll of damage for all, a save each, half on a success, rounded down" {
              let outcome = lair |> fight 1 Near |> breathe None [ 20; 1 ]

              Expect.equal (saves outcome) [ miraId, true; bramId, false ] "Mira holds, Bram does not"
              Expect.equal (harms outcome.Events) [ miraId, 22, Cold; bramId, 45, Cold ] "half of 45, then 45"
              Expect.equal (poolOf outcome.World) (Some 0) "the breath is spent"
              Expect.isEmpty outcome.Fallbacks "it is no changed order"
          }

          test "at Hard it is the whole turn: no Multiattack with it" {
              let outcome = lair |> fight 1 Close |> breathe (Some StoryDifficulty.Hard) [ 20; 20 ]
              Expect.isFalse (outcome.Rolls |> List.exists _.IsAttacked) "no claw"
          }

          test "the fallen are not caught, and with nobody standing it keeps on guard" {
              let one = lair |> felled bramId |> fight 1 Close |> breathe None [ 1; 10 ]
              Expect.equal (harms one.Events |> List.map (fun (who, _, _) -> who)) [ miraId ] "Mira alone"

              let none = lair |> felled bramId |> felled miraId |> fight 1 Close |> breathe None [ 10 ]
              Expect.isEmpty (harms none.Events) "nobody"
              Expect.equal (poolOf none.World) None "and the breath is kept"
          }

          test "from Far off the turn is spent coming Near, and the breath is kept" {
              let outcome = lair |> fight 1 Far |> breathe None [ 1 ]
              Expect.contains outcome.Rolls (Closed(dragonId, miraId, Near)) "it closes in"
              Expect.isEmpty (harms outcome.Events) "nobody is hurt"
              Expect.equal (poolOf outcome.World) None "not spent"
          }

          test "every die is the dragon's, and a Dodge does not help the save" {
              let streams id =
                  if id = dragonId then
                      Rng.fixedRolls (nineFives @ [ 1; 20 ])
                  else
                      { Next = fun _ -> failtestf "%A drew a die" id }

              let outcome = Round.roundWith None streams (set [ miraId ]) (lair |> fight 1 Close) [ breath ]

              Expect.equal
                  (saves outcome)
                  [ miraId, false; bramId, true ]
                  "one die each: with Advantage Mira would have the 20"
          }

          test "a hero who falls to it loses Concentration" {
              let held =
                  { Spell = "bless"
                    Until = None
                    EndsAfterRound = None
                    Holds = [] }

              let outcome =
                  Evolve.fold (lair |> withHp bramId 30 |> fight 1 Close) [ ConcentrationStarted(bramId, held) ]
                  |> breathe None [ 20; 1 ]

              Expect.equal outcome.World.Characters[bramId].Life Down "Bram falls"
              Expect.isNone outcome.World.Characters[bramId].Concentration "and holds no spell"
          }

          test "Gentle's mercy spares one hero, not both" {
              let outcome =
                  Evolve.fold (lair |> withHp miraId 30 |> withHp bramId 30 |> fight 1 Close) [ MercyBegan ]
                  |> breathe (Some StoryDifficulty.Gentle) [ 1; 1 ]

              let lives = [ miraId; bramId ] |> List.map (fun id -> outcome.World.Characters[id].Life)
              Expect.equal lives [ Alive; Down ] "the first is spared, the second falls"
          }

          test "outside a fight nobody can be ordered to breathe" {
              let outcome = Mechanics.run (Rng.fixedRolls []) lair [ breath ]
              Expect.equal outcome.Rolls [ Refused(dragonId, "there is no fight") ] "refused, with no die"
          }

          test "the storyteller cannot spend a breath" {
              let _, _, rejected =
                  Decide.applyOps
                      (ctx [])
                      (Evolve.fold lair [ ResourceGranted(dragonId, Srd.BreathPool, pool 1) ])
                      [ SpendResource(dragonId, Srd.BreathPool, 1) ]

              Expect.equal rejected.Length 1 "refused"
          } ]

[<Tests>]
let returning =
    let back face current = current |> FoeAi.recharge hard (fun _ -> Rng.fixedRolls [ face ])

    /// Twenty pages of one fight, the heroes healed after each: the breath in store before the page, whether the page shows
    /// one coming, whether the dragon breathed, and the world after.
    let pagesAt difficulty from =
        let step (current: World, last, seen) page =
            match Combat.playRoundWith difficulty 11UL page current [ dragonId, Close ] last [] with
            | None -> current, last, seen
            | Some round ->
                let breathed = round.Orders |> List.exists _.Kind.IsBreathe
                let was = poolOf current
                let after = Evolve.fold round.Outcome.World (Combat.close round.Outcome.World)

                after |> withHp miraId 100 |> withHp bramId 100,
                round.Orders,
                seen @ [ was, shows round.Outcome.Events, breathed ]

        let after, _, seen = [ 1..20 ] |> List.fold step (from, [], [])
        after, seen

    testList
        "a spent breath (#407)"
        [ test "comes back on a 5 or a 6 at Hard" {
              let current = lair |> spent |> fight 2 Close

              for face in 1..6 do
                  let expected = if face >= 5 then [ ResourceSet(dragonId, Srd.BreathPool, 1) ] else []
                  Expect.equal (back face current) expected $"a {face}"
          }

          test "never comes back in the same fight at Normal, and no die is rolled for it" {
              let noDraw _ : Rng = { Next = fun _ -> failtest "no draw expected" }

              for difficulty in [ None; Some StoryDifficulty.Gentle; normal ] do
                  Expect.isEmpty (lair |> spent |> fight 2 Close |> FoeAi.recharge difficulty noDraw) $"{difficulty}"

              let after, seen = pagesAt normal lair
              let expected = (true, false) :: (false, true) :: List.replicate 18 (false, false)

              Expect.equal
                  (seen |> List.map (fun (_, shown, breathed) -> shown, breathed))
                  expected
                  "shown, then breathed, once"

              let again = after |> change dragonId (fun dragon -> { dragon with Attitude = Hostile })
              let next = { again with Combat = None }
              Expect.equal (poolOf next) (Some 0) "it is still spent when the fight is over"

              let pages =
                  pagesAt normal next
                  |> snd
                  |> List.truncate 2
                  |> List.map (fun (_, shown, breathed) -> shown, breathed)

              Expect.equal pages [ true, false; false, true ] "a new fight has a breath of its own, and shows it"
          }

          test "no die is rolled for a ready breath, a creature without one, or a dragon that has fallen" {
              let noDraw _ : Rng = { Next = fun _ -> failtest "no draw expected" }
              let slain = lair |> spent |> change dragonId (fun dragon -> { dragon with Life = Dead })

              for current in [ lair; slain ] do
                  Expect.isEmpty (current |> fightWith [ wolfId ] 2 Close |> FoeAi.recharge hard noDraw) "nothing"
          }

          test "stays spent from page to page until the die says so, in a whole fight at Hard" {
              let _, seen = pagesAt hard lair

              let pools = seen |> List.map (fun (was, _, _) -> was)

              Expect.equal (List.head seen) (None, true, false) "the first page shows it, and no more"

              for (_, shown, _), (was, _, breathed) in List.pairwise seen do
                  Expect.equal breathed shown "it breathes when, and only when, the page before showed it"
                  Expect.equal breathed (was <> Some 0) "and whenever it has one"

              Expect.contains pools (Some 0) "it was spent for a while"
              Expect.contains pools (Some 1) "it came back"
          }

          test "counts when code asks whether the fight is won (#401): not while a breath can still fell a hero" {
              let current hp dragonHp =
                  drawn lair
                  |> withHp miraId hp
                  |> withHp bramId hp
                  |> change dragonId (fun dragon ->
                      { dragon with
                          Hp = { dragon.Hp with Current = dragonHp } })
                  |> fight 3 Close

              let decided difficulty world = Combat.decided difficulty 7UL 9 world []
              Expect.isFalse (decided hard (current 40 12)) "its breath is ready"
              Expect.isTrue (decided None (current 40 12)) "without a difficulty it never breathes"
              Expect.isFalse (decided normal (current 40 12)) "at Normal its one breath is still to come"
              Expect.isTrue (decided normal (current 40 12 |> spent)) "at Normal a spent breath is gone for this fight"

              let play =
                  Combat.playRoundWith hard 7UL 9 (current 200 1) [] [] [ dodge miraId; dodge bramId ] |> Option.get

              let after = play.Outcome.World
              Expect.exists play.Orders _.Kind.IsBreathe "it breathes"
              Expect.isTrue (decided hard (current 200 1)) "and is beaten all the same"
              Expect.isSome (Combat.ending after after.Combat.Value) "the fight ends on that page"
          }

          test "is ready again when a new fight begins" {
              let began =
                  fst (Combat.ambushWith hard 7UL 3 (spent lair) [ StartFight([ dragonId ], false, "it lands") ])

              Expect.equal (poolOf (Evolve.fold (spent lair) began)) (Some 1) "ambush"

              let stale = spent lair |> drawn
              let attacked = Combat.playRoundWith hard 7UL 4 stale [ dragonId, Close ] [] [] |> Option.get

              Expect.isFalse
                  (attacked.Orders |> List.exists _.Kind.IsBreathe)
                  "a sign from the last fight is no sign in this one"

              Expect.equal (poolOf attacked.Outcome.World) (Some 1) "ready"
              Expect.isTrue (shows attacked.Outcome.Events) "and shown"
          } ]

[<Tests>]
let shown =
    let signs difficulty current = FoeAi.signs difficulty current
    let sign = ResourceGranted(dragonId, Srd.BreathSign, pool 1)
    let gone = ResourceSet(dragonId, Srd.BreathSign, 0)

    testList
        "a breath is seen coming (#443)"
        [ test "at a round's end when it serves in the next one, at Normal and Hard only" {
              for zone in [ Close; Near ] do
                  for round in [ 1; 6 ] do
                      for difficulty in [ normal; hard ] do
                          Expect.equal (lair |> fight round zone |> signs difficulty) [ sign ] $"{difficulty}, {round}"

              for difficulty in [ None; Some StoryDifficulty.Gentle ] do
                  Expect.isEmpty (lair |> fight 1 Close |> signs difficulty) $"{difficulty}"
          }

          test "not by one that is Far off, spent, helpless, beaten, or that has yielded; and an old sign is then gone" {
              let helpless =
                  change dragonId (fun dragon ->
                      { dragon with
                          Conditions = Map [ Stunned, None ] })

              let slain = change dragonId (fun dragon -> { dragon with Life = Dead })
              let yielded = change dragonId (fun dragon -> { dragon with Attitude = Indifferent })

              for name, current in
                  [ "far", lair |> fight 1 Far
                    "spent", lair |> spent |> fight 1 Close
                    "helpless", lair |> helpless |> fight 1 Close ] do
                  Expect.isEmpty (signs hard current) name
                  Expect.equal (current |> drawn |> signs hard) [ gone ] name

              for beaten in [ slain; yielded ] do
                  Expect.isEmpty (lair |> beaten |> fight 1 Close |> drawn |> signs hard) "out of the fight"
          }

          test
              "against a hero alone it is shown for round 2 only, and it does not come if the second falls after it is shown" {
              let alone = lair |> felled bramId
              Expect.equal (alone |> fight 1 Close |> signs normal) [ sign ] "for round 2"
              Expect.isEmpty (alone |> fight 2 Close |> signs normal) "not for round 3"

              let shownToTwo = alone |> drawn |> fight 4 Close
              Expect.equal (chosen shownToTwo) (Some "claws") "two saw it, one is left"
              Expect.equal (signs normal shownToTwo) [ gone ] "a later breath is shown again"
          }

          test "one that comes Near in a round is shown at that round's end" {
              let page = Combat.playRoundWith normal 7UL 5 (lair |> fight 3 Far) [] [] [] |> Option.get
              Expect.isFalse (page.Orders |> List.exists _.Kind.IsBreathe) "it comes nearer"
              Expect.isTrue (shows page.Outcome.Events) "and draws in its breath"
              Expect.isTrue (isDrawn page.Outcome.World) "held"
          }

          test "not on a page whose fight is over" {
              let last =
                  drawn lair
                  |> withHp miraId 200
                  |> withHp bramId 200
                  |> change dragonId (fun dragon ->
                      { dragon with
                          Hp = { dragon.Hp with Current = 1 } })
                  |> fight 3 Close

              let beaten = Combat.playRoundWith hard 7UL 9 last [] [] [ dodge miraId; dodge bramId ] |> Option.get
              Expect.isFalse (shows beaten.Outcome.Events) "code ended a won fight"

              let flee id : PlannedAction =
                  { Actor = id
                    Intent = "runs"
                    Kind = Flee(LocationId "ledge-cave") }

              let fled =
                  Combat.playRoundWith normal 7UL 9 (lair |> fight 1 Close) [] [] [ flee miraId; flee bramId ]
                  |> Option.get

              Expect.isTrue (fled.Outcome.Events |> List.exists _.IsPartyMoved) "they got away"
              Expect.isFalse (shows fled.Outcome.Events) "nobody is left to see it"

              let yieldTo id : PlannedAction =
                  { Actor = id
                    Intent = "yields"
                    Kind = Yield "enough" }

              let yielded =
                  Combat.playRoundWith normal 7UL 9 (lair |> fight 1 Close) [] [] [ yieldTo miraId; yieldTo bramId ]
                  |> Option.get

              Expect.isTrue (yielded.Outcome.Events |> List.contains (FightEnded FightEnd.Surrendered)) "they gave up"
              Expect.isFalse (shows yielded.Outcome.Events) "nobody is threatened any more"
          }

          test "the storyteller cannot spend a sign" {
              let _, _, rejected =
                  Decide.applyOps (ctx []) (drawn lair) [ SpendResource(dragonId, Srd.BreathSign, 1) ]

              Expect.equal rejected.Length 1 "refused"
          } ]
