/// What a hero's won act gives in a fight (#398) and a won fight that ends on its page (#401);
/// docs/design/clever-acts.md.
module RPGGen.Core.Tests.EdgeTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private banditId = CharacterId "bandit"
let private thugId = CharacterId "bandit-captain"
let private zombieId = CharacterId "zombie"

let private arena =
    let built, _ =
        apply
            world
            [ npc "Bandit" (Some "bandit")
              npc "Bandit Captain" (Some "bandit-captain")
              npc "Zombie" (Some "zombie") ]

    Evolve.fold built ([ banditId; thugId; zombieId ] |> List.map (fun id -> AttitudeChanged(id, Hostile)))

let private update id (change: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

let private withHp id hp =
    update id (fun character ->
        { character with
            Hp = { character.Hp with Current = hp } })

let private withMax id hp =
    update id (fun character ->
        { character with
            Hp =
                { character.Hp with
                    Current = hp
                    Max = hp } })

let private foe id zone =
    { Id = id
      Side = FoeSide
      Initiative = 5
      Zone = Some zone }

/// Mira, then Bram, then the foes.
let private fighting (foes: Combatant list) (current: World) =
    let hero id initiative =
        { Id = id
          Side = PartySide
          Initiative = initiative
          Zone = None }

    Evolve.fold
        current
        [ FightBegan
              { Round = 1
                Order = hero miraId 20 :: hero bramId 15 :: foes
                Timers = []
                StartedOnPage = 3
                Fled = None
                Edges = None } ]

let private order actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private check skill = Check("a trick", skill, Difficulty.Easy, Normal, None)

let private dodge actor = order actor "keeps on guard" (Dodge "on guard")

let private dice (rolls: (CharacterId * int list) list) =
    let streams = rolls |> List.map (fun (id, values) -> id, Rng.fixedRolls values) |> Map.ofList
    // Anyone else may take a turn, but a draw fails the test.
    fun id -> streams.TryFind id |> Option.defaultValue (Rng.fixedRolls [])

/// One round with these answers and dice.
let private play answers rolls (current: World) orders =
    Round.roundAnswered answers None (dice rolls) Set.empty current orders

let private answered (action: PlannedAction) answer : RulingAnswers =
    RulingAnswers.none |> Map.add (action.Actor, action.Intent) answer

let private won (events: Event list) =
    events
    |> List.choose (function
        | EdgeWon edge -> Some(edge.On, edge.Kind, edge.By, edge.EndsAfterRound)
        | _ -> None)

let private ended (events: Event list) =
    events
    |> List.choose (function
        | EdgeEnded(who, kind) -> Some(who, kind)
        | _ -> None)

let private give edges (current: World) =
    edges
    |> List.map (fun (on, kind) ->
        EdgeWon
            { On = on
              Kind = kind
              By = miraId
              EndsAfterRound = 2 })
    |> Evolve.fold current

let private advantageOf who (outcome: RoundOutcome) =
    outcome.Rolls
    |> List.pick (function
        | Attacked(attacker, _, _, roll, _, _, _, _) when attacker = who -> Some roll.Advantage
        | _ -> None)

let private oneBandit = arena |> fighting [ foe banditId Close ]

[<Tests>]
let wonActs =
    testList
        "won acts in a fight (#398)"
        [ let trick = order miraId "throws sand in the bandit's eyes" (check (SkillCheck SleightOfHand))

          test "each answer gives its edge, for three rounds more" {
              let edge answer =
                  (play
                      (answered trick (EdgeAnswer(banditId, answer)))
                      [ miraId, [ 20 ] ]
                      oneBandit
                      [ trick; dodge bramId; dodge banditId ])
                      .Events
                  |> won

              Expect.equal (edge Opening) [ banditId, EdgeKind.Open, miraId, 4 ] "an opening"
              Expect.equal (edge Hinder) [ banditId, EdgeKind.Hindered, miraId, 4 ] "hindered"
              Expect.equal (edge NoEdge) [] "nothing to do with the fight"
          }

          test "an act nobody was asked about, a lost roll, and an answer about a foe who is gone give nothing" {
              let edges answers rolled current =
                  (play answers [ miraId, [ rolled ] ] current [ trick; dodge bramId; dodge banditId ]).Events |> won

              let hinder = answered trick (EdgeAnswer(banditId, Hinder))
              Expect.equal (edges hinder 20 oneBandit).Length 1 "won"
              Expect.equal (edges hinder 1 oneBandit) [] "lost"
              Expect.equal (edges RulingAnswers.none 20 oneBandit) [] "a typed command"

              let fallen =
                  arena
                  |> fighting [ foe thugId Close; foe banditId Close ]
                  |> update banditId (fun bandit -> { bandit with Life = Dead })

              let orders = [ trick; dodge bramId; dodge thugId ]
              Expect.equal (play hinder [ miraId, [ 20 ] ] fallen orders |> _.Events |> won) [] "not the other foe"
          }

          test "a won try to get out of the way is a Dodge until the hero's next turn (#547)" {
              let away = order miraId "rolls away from the blade" (check (SkillCheck Acrobatics))
              let clear = answered away (EdgeAnswer(banditId, Clear))
              let strike = order banditId "strikes" (Attack(miraId, None))

              let round answers rolled current mirasOrder =
                  play
                      answers
                      [ miraId, [ rolled; rolled ]; banditId, [ 2; 3 ] ]
                      current
                      [ mirasOrder; dodge bramId; strike ]

              let first = round clear 20 oneBandit away
              Expect.equal (advantageOf banditId first) Disadvantage "won"

              Expect.equal
                  (first.Rolls |> List.filter _.IsAttacked)
                  ((round RulingAnswers.none 20 oneBandit (dodge miraId)).Rolls |> List.filter _.IsAttacked)
                  "the same blow as at a Dodge"

              Expect.equal (advantageOf banditId (round clear 1 oneBandit away)) Normal "lost"

              Expect.equal
                  (advantageOf banditId (round (answered away (EdgeAnswer(banditId, NoEdge))) 20 oneBandit away))
                  Normal
                  "no answer that says so"

              let held =
                  oneBandit
                  |> update miraId (fun mira ->
                      { mira with
                          Conditions = mira.Conditions.Add(Grappled, None) })

              Expect.equal (advantageOf banditId (round clear 20 held away)) Normal "she broke free, and did only that"
          }

          test "a try won after the foe's blow counts against its next one, and no longer (#547)" {
              let foeFirst =
                  oneBandit
                  |> fun current ->
                      { current with
                          Combat =
                              current.Combat
                              |> Option.map (fun fight ->
                                  { fight with
                                      Order =
                                          fight.Order |> List.sortBy (fun one -> if one.Side = FoeSide then 0 else 1) }) }

              let away = order miraId "rolls away from the blade" (check (SkillCheck Acrobatics))
              let strike = order banditId "strikes" (Attack(miraId, None))
              let dice = [ miraId, [ 20 ]; banditId, [ 2; 3 ] ]

              let one =
                  play (answered away (EdgeAnswer(banditId, Clear))) dice foeFirst [ strike; away; dodge bramId ]

              Expect.equal (advantageOf banditId one) Normal "it struck first"

              let next = Evolve.fold one.World (Round.endRound one.World)

              let two =
                  play RulingAnswers.none dice next [ strike; order miraId "waits" (NoRoll "waits"); dodge bramId ]

              Expect.equal (advantageOf banditId two) Disadvantage "its next blow"
              Expect.isFalse (Active.has Dodging two.World.Characters[miraId]) "over as her turn began"
          }

          test "a hero in hiding who gets out of the way is not seen (#547)" {
              let away = order miraId "rolls away from the blade" (check (SkillCheck Acrobatics))
              let hidden = oneBandit |> give [ miraId, EdgeKind.Hidden ]

              let outcome =
                  play
                      (answered away (EdgeAnswer(banditId, Clear)))
                      [ miraId, [ 20 ] ]
                      hidden
                      [ away; dodge bramId; dodge banditId ]

              Expect.equal (ended outcome.Events) [] "still hidden"
          }

          test "the act is aimed at the foe whose name it says the most of, else the nearest" {
              let foes = [ zombieId; banditId; thugId ]

              let on intent =
                  Edges.asked None oneBandit foes (order miraId intent (check (SkillCheck SleightOfHand)))
                  |> Option.map (fun (_, foe) -> foe.Id)

              Expect.equal (on "throws sand at the bandit") (Some banditId) "the bandit"
              Expect.equal (on "throws sand in the bandit captain's eyes") (Some thugId) "not the plain bandit"
              Expect.equal (on "kicks over the brazier") (Some zombieId) "the first, the nearest"
          }

          test "a contest of strength closes in first" {
              for skill in [ SkillCheck Athletics; AbilityCheck Strength ] do
                  let shove = order miraId "shoves him" (Contest(skill, banditId, SkillCheck Athletics))
                  let far = arena |> fighting [ foe banditId Far ]
                  let outcome = play RulingAnswers.none [] far [ shove; dodge bramId; dodge banditId ]
                  Expect.contains outcome.Events (ZoneChanged(banditId, Near)) "one zone nearer"
                  Expect.isFalse (outcome.Rolls |> List.exists _.IsContested) "no contest yet"
          }

          test "the Resolver adds no condition beside an edge, and cannot talk down a foe that held" {
              let edge kind =
                  EdgeWon
                      { On = banditId
                        Kind = kind
                        By = miraId
                        EndsAfterRound = 9 }

              let fight = oneBandit.Combat.Value
              let blind = AddCondition(banditId, Blinded, None)

              Expect.equal
                  (Combat.dropResolverProne fight [] [ edge EdgeKind.Hindered ] [ blind ])
                  ([], [ blind ])
                  "dropped"

              Expect.equal (Combat.dropResolverProne fight [] [] [ blind ]) ([ blind ], []) "kept"

              let d20 =
                  { Faces = [ 20 ]
                    Kept = 20
                    Modifier = 0
                    Total = 20
                    Advantage = Normal }

              let talked = [ Checked(miraId, SkillCheck Persuasion, 10, d20, true) ]
              Expect.equal (Combat.stopCauses oneBandit [] talked) (set [ banditId ]) "may be talked down"
              let held = Evolve.fold oneBandit [ edge EdgeKind.Steeled ]
              Expect.isEmpty (Combat.stopCauses held [] talked) "it held"
          }

          test "an opening gives every hero's attack Advantage" {
              let strike actor = order actor "strikes" (Attack(banditId, None))

              let outcome =
                  play
                      RulingAnswers.none
                      [ miraId, [ 2; 3 ]; bramId, [ 4; 5 ] ]
                      (oneBandit |> give [ banditId, EdgeKind.Open ])
                      [ strike miraId; strike bramId; dodge banditId ]

              Expect.equal (advantageOf miraId outcome) Advantage "the first attack"
              Expect.equal (advantageOf bramId outcome) Advantage "the next hero's too"
              Expect.equal (ended outcome.Events) [] "it lasts its time"
          }

          test "a hindered foe attacks with Disadvantage all the while; an unbalanced one once" {
              let strike = order banditId "strikes" (Attack(miraId, None))

              let outcome kind =
                  play
                      RulingAnswers.none
                      [ banditId, [ 2; 3 ] ]
                      (oneBandit |> give [ banditId, kind ])
                      [ dodge bramId; order miraId "waits" (NoRoll "waits"); strike ]

              let hindered = outcome EdgeKind.Hindered
              Expect.equal (advantageOf banditId hindered) Disadvantage "hindered"
              Expect.equal (ended hindered.Events) [] "still hindered"

              let unbalanced = outcome EdgeKind.Unbalanced
              Expect.equal (advantageOf banditId unbalanced) Disadvantage "unbalanced"
              Expect.equal (ended unbalanced.Events) [ banditId, EdgeKind.Unbalanced ] "once"
          }

          test "a won Stealth check hides the hero: foes strike with Disadvantage, the hero's next blow has Advantage" {
              let hide = order miraId "slips into the shadows" (check (SkillCheck Stealth))

              let hidden = play RulingAnswers.none [ miraId, [ 20 ] ] oneBandit [ hide; dodge bramId; dodge banditId ]

              Expect.equal (won hidden.Events) [ miraId, EdgeKind.Hidden, miraId, 2 ] "hidden"

              let next =
                  play
                      RulingAnswers.none
                      [ miraId, [ 2; 3 ]; banditId, [ 2 ] ]
                      hidden.World
                      [ order miraId "strikes" (Attack(banditId, None))
                        dodge bramId
                        order banditId "strikes" (Attack(miraId, None)) ]

              Expect.equal (advantageOf miraId next) Advantage "from hiding"
              Expect.equal (advantageOf banditId next) Normal "seen again"
          }

          test "a hero who hides from a foe that fell first in the round still hides (#479)" {
              let start =
                  arena
                  |> fighting [ foe banditId Close; foe thugId Close ]
                  |> update banditId (fun bandit -> { bandit with Life = Dead })

              let hides skill =
                  let hide =
                      order miraId "hides behind the rocks" (Contest(SkillCheck skill, banditId, SkillCheck Perception))

                  play RulingAnswers.none [ miraId, [ 20 ] ] start [ hide; dodge bramId; dodge thugId ]

              Expect.equal (won (hides Stealth).Events) [ miraId, EdgeKind.Hidden, miraId, 2 ] "hidden"
              Expect.exists (hides Athletics).Rolls _.IsRefused "nobody to wrestle"
          }

          test "any act against a foe ends hiding, won or lost; hiding again and an act on nobody do not" {
              let hidden = oneBandit |> give [ miraId, EdgeKind.Hidden ]

              let endings answer kind rolls =
                  let act = order miraId "tries it" kind
                  let answers = answer |> Option.map (answered act) |> Option.defaultValue RulingAnswers.none

                  (play answers [ miraId, rolls ] hidden [ act; dodge bramId; dodge banditId ]).Events |> ended

              let seen = [ miraId, EdgeKind.Hidden ]
              let strength = Contest(SkillCheck Athletics, banditId, SkillCheck Athletics)
              let trick = check (SkillCheck SleightOfHand)

              for rolls in [ [ 20; 1 ]; [ 1; 20 ] ] do
                  for hold in [ Grapple; ShoveDown; PushAway ] do
                      Expect.equal (endings (Some(ContestAnswer hold)) strength rolls) seen $"{hold} {rolls}"

              for roll in [ 20; 1 ] do
                  Expect.equal (endings (Some(EdgeAnswer(banditId, Hinder))) trick [ roll ]) seen $"a trick {roll}"

                  Expect.isEmpty
                      (endings (Some(EdgeAnswer(banditId, NoEdge))) trick [ roll ])
                      $"no foe's business {roll}"

                  Expect.isEmpty (endings None (check (SkillCheck Stealth)) [ roll ]) $"hiding again {roll}"
          }

          test "a hero who falls is not hidden, and is not when they are up again" {
              let current = oneBandit |> withHp miraId 1 |> give [ miraId, EdgeKind.Hidden; banditId, EdgeKind.Open ]

              let struck =
                  play
                      RulingAnswers.none
                      [ banditId, [ 19; 18; 6; 6; 6 ] ]
                      current
                      [ order miraId "waits" (NoRoll "waits")
                        dodge bramId
                        order banditId "strikes" (Attack(miraId, None)) ]

              Expect.equal struck.World.Characters[miraId].Life Down "she falls"

              let edges (world: World) =
                  world.Combat
                  |> Option.bind _.Edges
                  |> Option.defaultValue []
                  |> List.map (fun edge -> edge.On, edge.Kind)

              Expect.equal (edges struck.World) [ banditId, EdgeKind.Open ] "only the foe's edge is left"
              let up = Evolve.fold struck.World [ LifeChanged(miraId, Alive) ]
              Expect.equal (edges up) [ banditId, EdgeKind.Open ] "up again, in plain sight"
          }

          test "Medicine, saving throws and a held hero's struggle are not asked about" {
              let asked current kind =
                  Edges.asked None current [ banditId ] (order miraId "tries it" kind) |> Option.isSome

              let held =
                  oneBandit
                  |> update miraId (fun mira ->
                      { mira with
                          Conditions = Map [ Grappled, None ] })

              Expect.isTrue (asked oneBandit (check (SkillCheck Performance))) "a trick is"
              Expect.isTrue (asked oneBandit (check (AbilityCheck Strength))) "so is heaving at something"
              Expect.isFalse (asked oneBandit (check (SkillCheck Medicine))) "tending"
              Expect.isFalse (asked oneBandit (check (SavingThrow Dexterity))) "a save"
              Expect.isFalse (asked held (check (SkillCheck Athletics))) "breaking free"
              Expect.isFalse (asked oneBandit (Attack(banditId, None))) "a blow"
          }

          test "a held hero who breaks free wins only that" {
              let held =
                  oneBandit
                  |> update miraId (fun mira ->
                      { mira with
                          Conditions = Map [ Grappled, None ] })

              let outcome =
                  play
                      RulingAnswers.none
                      [ miraId, [ 20 ] ]
                      held
                      [ order miraId "wrenches loose" (check (SkillCheck Athletics)); dodge bramId; dodge banditId ]

              Expect.contains outcome.Events (ConditionRemoved(miraId, Grappled)) "free"
              Expect.equal (won outcome.Events) [] "no edge"
          }

          testList
              "contests of strength"
              [ for skill in [ SkillCheck Athletics; AbilityCheck Strength ] do
                    let shove intent = order miraId intent (Contest(skill, banditId, SkillCheck Athletics))

                    let outcome answer intent =
                        let act = shove intent

                        let answers = answer |> Option.map (answered act) |> Option.defaultValue RulingAnswers.none

                        play answers [ miraId, [ 20; 1 ] ] oneBandit [ act; dodge bramId; dodge banditId ]

                    test $"{skill}: a knock-down gives Prone and no edge" {
                        let events = (outcome (Some(ContestAnswer ShoveDown)) "barges him").Events

                        Expect.exists
                            events
                            (fun event ->
                                match event with
                                | ConditionAdded(who, Prone, _) -> who = banditId
                                | _ -> false)
                            "Prone"

                        Expect.equal (won events) [] "no edge as well"
                    }

                    test $"{skill}: a push moves him back and leaves him open" {
                        let events = (outcome (Some(ContestAnswer PushAway)) "barges him").Events
                        Expect.contains events (ZoneChanged(banditId, Near)) "back a zone"
                        Expect.equal (won events) [ banditId, EdgeKind.Open, miraId, 4 ] "open to the party"
                    }

                    test $"{skill}: a contest that is no hold or shove takes the edge answer" {
                        let events = (outcome (Some(EdgeAnswer(banditId, Opening))) "wrestles his shield aside").Events
                        Expect.equal (won events) [ banditId, EdgeKind.Open, miraId, 4 ] "an opening"
                    } ]

          test "an edge ends with the round it lasts through" {
              let edged = oneBandit |> give [ banditId, EdgeKind.Hindered ]
              Expect.equal (ended (Round.endRound edged)) [] "not after round 1"

              let second = Evolve.fold edged (Round.endRound edged)
              Expect.equal (ended (Round.endRound second)) [ banditId, EdgeKind.Hindered ] "after round 2"
          }

          test "a new edge of the same kind takes the old one's place" {
              let twice = oneBandit |> give [ banditId, EdgeKind.Open; banditId, EdgeKind.Open ]
              Expect.equal (twice.Combat |> Option.bind _.Edges |> Option.map _.Length) (Some 1) "one"
          }

          test "told to give up, a hurt foe saves and one in good health does not" {
              let threat = order miraId "tells the bandit to yield" (check (SkillCheck Intimidation))

              let saves hp =
                  let start = oneBandit |> withHp banditId hp

                  let outcome =
                      play
                          (answered threat (EdgeAnswer(banditId, GiveUp)))
                          [ miraId, [ 20 ] ]
                          start
                          [ threat; dodge bramId; dodge banditId ]

                  Expect.equal (won outcome.Events) [ banditId, EdgeKind.Unbalanced, miraId, 2 ] "thrown off meanwhile"
                  Expect.equal outcome.Demanded [ banditId ] "told to give up"

                  FoeAi.moraleWith None (dice [ banditId, [ 2; 1 ] ]) outcome.Demanded start outcome.World
                  |> fst
                  |> List.length

              let most = oneBandit.Characters[banditId].Hp.Max
              Expect.equal (saves (most / 2)) 1 "hurt to half"
              Expect.equal (saves most) 0 "unhurt"
          }

          test "a hero without an order holds the blow at a foe who is told to give up (#584)" {
              let threat = order miraId "tells the bandit to yield" (check (SkillCheck Intimidation))
              let shot = order bramId "keeps attacking Bandit" (Attack(banditId, None))
              let hurt = oneBandit |> withHp banditId 2

              let bram given defaulted rolls current orders =
                  Round.roundDefaulted
                      defaulted
                      (answered threat (EdgeAnswer(banditId, given)))
                      None
                      (dice [ miraId, rolls; bramId, [ 1 ] ])
                      Set.empty
                      current
                      orders
                  |> _.Turns
                  |> List.find (fst >> (=) bramId)
                  |> snd

              let holds (rolls: RollResult list) = rolls |> List.exists _.IsSkipped
              let orders = [ threat; shot; dodge banditId ]
              Expect.isTrue (holds (bram GiveUp [ bramId ] [ 20 ] hurt orders)) "he may answer first"
              Expect.isFalse (holds (bram GiveUp [ bramId ] [ 1 ] hurt orders)) "the threat has failed"
              Expect.isFalse (holds (bram GiveUp [] [ 20 ] hurt orders)) "the player had Bram strike"
              Expect.isFalse (holds (bram Opening [ bramId ] [ 20 ] hurt orders)) "another act"
              let steeled = hurt |> give [ banditId, EdgeKind.Steeled ]
              Expect.isFalse (holds (bram GiveUp [ bramId ] [ 20 ] steeled orders)) "he has held already"

              let hale = oneBandit
              Expect.isFalse (holds (bram GiveUp [ bramId ] [ 20 ] hale orders)) "in good health he would not answer"

              let strikes = order bramId "a second blow" (UseFeature(FeatureId "flurry-of-blows", Some banditId))

              Expect.isFalse
                  (holds (bram GiveUp [ bramId ] [ 20 ] hurt (strikes :: orders)))
                  "the player had Bram do something"

              // Bram's turn comes before the threat.
              let later =
                  { hurt with
                      Combat =
                          hurt.Combat
                          |> Option.map (fun fight ->
                              { fight with
                                  Order =
                                      fight.Order
                                      |> List.sortBy (fun one ->
                                          if one.Id = bramId then 0
                                          elif one.Id = miraId then 1
                                          else 2) }) }

              Expect.isTrue (holds (bram GiveUp [ bramId ] [ 1 ] later orders)) "nobody knows yet"
          }

          test "the blow is not held for a foe who has fallen meanwhile (#584)" {
              let threat = order miraId "tells the bandit to yield" (check (SkillCheck Intimidation))
              let shot = order bramId "keeps attacking Bandit" (Attack(banditId, None))

              // The captain is a third hero here, whose turn comes between the threat and Bram.
              let current =
                  arena
                  |> withHp banditId 1
                  |> update thugId (fun captain -> { captain with Attitude = Friendly })
                  |> fun world ->
                      { world with
                          Party = world.Party @ [ thugId ] }
                  |> fighting
                      [ { Id = thugId
                          Side = PartySide
                          Initiative = 18
                          Zone = None }
                        foe banditId Close
                        foe zombieId Close ]
                  |> fun world ->
                      { world with
                          Combat =
                              world.Combat
                              |> Option.map (fun fight ->
                                  { fight with
                                      Order = fight.Order |> List.sortByDescending _.Initiative }) }

              let bram killer =
                  let outcome =
                      Round.roundDefaulted
                          [ bramId ]
                          (answered threat (EdgeAnswer(banditId, GiveUp)))
                          None
                          (dice [ miraId, [ 20 ]; thugId, [ 20; 6; 6; 6; 6; 6; 6 ]; bramId, [ 1; 1 ] ])
                          Set.empty
                          current
                          [ threat; killer; shot; dodge banditId; dodge zombieId ]

                  outcome.World.Characters[banditId].Life, outcome.Turns |> List.find (fst >> (=) bramId) |> snd

              let life, rolls = bram (order thugId "shoots the bandit" (Attack(banditId, None)))
              Expect.equal life Dead "the bandit has fallen"
              Expect.isFalse (rolls |> List.exists _.IsSkipped) "Bram does not wait for a dead man"

              let life, rolls = bram (dodge thugId)
              Expect.equal life Alive "the bandit stands"
              Expect.isTrue (rolls |> List.exists _.IsSkipped) "and may answer first"
          }

          test "a blow that was held is repeated in the next round (#584)" {
              let sword = AttackChoice.weaponInHand oneBandit oneBandit.Characters[bramId] |> Option.map _.Id
              let shot = order bramId "keeps attacking Bandit" (Attack(banditId, sword))

              let all, defaulted =
                  CombatOrders.withDefaults oneBandit oneBandit.Combat.Value [ shot ] [ dodge miraId; dodge banditId ]

              Expect.equal defaulted [ bramId ] "nobody named Bram"
              Expect.isTrue (all |> List.exists (fun one -> one.Actor = bramId && one.Kind = shot.Kind)) "the same blow"
          }

          test "told to give up, an unhurt foe saves when it is the last of several, not while another stands" {
              let saves current =
                  FoeAi.moraleWith None (dice [ thugId, [ 20 ]; banditId, [ 20 ] ]) [ thugId ] current current
                  |> fst
                  |> List.length

              let two = arena |> fighting [ foe thugId Close; foe banditId Close ]
              Expect.equal (saves two) 0 "another stands"
              let slain = two |> update banditId (fun bandit -> { bandit with Life = Dead })
              Expect.equal (saves slain) 1 "the other fell"
              Expect.equal (saves (Evolve.fold two [ CombatantLeft(banditId, LeftHow.Fled) ])) 1 "the other fled"
              Expect.equal (saves (Evolve.fold two [ AttitudeChanged(banditId, Indifferent) ])) 1 "the other yielded"

              Expect.equal (saves (arena |> fighting [ foe thugId Close ])) 0 "it was always alone"
          }

          test "a foe that holds when told to give up is not asked again" {
              let start = oneBandit |> withHp banditId 1
              let rolls, held = FoeAi.moraleWith None (dice [ banditId, [ 20 ] ]) [ banditId ] start start
              Expect.equal rolls.Length 1 "one save"

              Expect.equal
                  (won held |> List.map (fun (on, kind, _, _) -> on, kind))
                  [ banditId, EdgeKind.Steeled ]
                  "it held"

              let again = Evolve.fold start held
              Expect.isEmpty (FoeAi.moraleWith None (dice []) [ banditId ] again again |> fst) "not again"
          } ]

[<Tests>]
let wonFights =
    testList
        "a won fight ends on its page (#401)"
        [ let strong = arena |> withMax miraId 40 |> withMax bramId 40

          let page current =
              Combat.playRoundWith None 7UL 9 current [] [] [ dodge miraId; dodge bramId ]
              |> Option.defaultWith (fun () -> failtest "a round")

          test "one nearly beaten foe against two strong heroes: the page finishes the fight" {
              let current = strong |> withHp zombieId 1 |> fighting [ foe zombieId Close ]
              Expect.isTrue (Combat.decided None 7UL 9 current []) "decided"
              let after = (page current).Outcome.World
              Expect.equal (Combat.ending after after.Combat.Value) (Some FightEnd.Won) "over"
              Expect.equal after.Characters[zombieId].Life Dead "a mindless foe falls"
          }

          test "the last blows do not kill one whom the player wants alive, and are asked about (#546)" {
              let current = strong |> withHp zombieId 4 |> fighting [ foe zombieId Close ]
              let sword = AttackChoice.weaponInHand current current.Characters[bramId] |> Option.map _.Id
              let blow = order bramId "strikes the zombie" (Attack(zombieId, sword))

              let ends answers =
                  [ 1UL .. 20UL ]
                  |> List.map (fun seed ->
                      (Combat.playRoundAnswered None [] answers None seed 9 current [] [] [ dodge miraId; blow ]
                       |> Option.get)
                          .Outcome)

              let life (outcome: RoundOutcome) = outcome.World.Characters[zombieId].Life
              let plain = ends RulingAnswers.none
              Expect.all plain (fun outcome -> life outcome = Dead) "as ever"
              Expect.all plain (fun outcome -> outcome.Felled = [ blow, zombieId ]) "asked about once"
              let wish = RulingAnswers.none.Add((bramId, blow.Intent), SpareAnswer [ zombieId ])
              let spared = ends wish
              Expect.all spared (fun outcome -> life outcome = Alive) "alive"
              Expect.all spared _.Felled.IsEmpty "and not asked about again"

              let repeated =
                  (Combat.playRoundAnswered None [] RulingAnswers.none None 3UL 9 current [] [ blow ] [ dodge miraId ]
                   |> Option.get)
                      .Outcome

              Expect.equal repeated.Felled [ blow, zombieId ] "a blow that code repeats is asked about too"
          }

          test "a held or helpless foe is a captive, not a corpse" {
              for condition in [ Grappled; Unconscious ] do
                  let current =
                      strong
                      |> withHp thugId 1
                      |> update thugId (fun captain ->
                          { captain with
                              Conditions = Map [ condition, None ] })
                      |> fighting [ foe thugId Close ]

                  let events = FoeAi.overcome (dice []) current current.Combat.Value
                  Expect.equal events [ AttitudeChanged(thugId, Indifferent) ] $"{condition}"
          }

          test "a foe in good health is still a fight" {
              let current = strong |> fighting [ foe banditId Close ]
              Expect.isFalse (Combat.decided None 7UL 9 current []) "fresh"
          }

          test "a hurt party is still in a fight, whatever the foe has left" {
              let current =
                  arena |> withHp miraId 1 |> withHp bramId 1 |> withHp thugId 20 |> fighting [ foe thugId Close ]

              Expect.isFalse (Combat.decided None 7UL 9 current []) "the captain may yet win"
          }

          test "several foes, one of whom runs: the fight ends once, and each foe is paid for once" {
              let current =
                  strong
                  |> withHp zombieId 1
                  |> withHp banditId 1
                  |> fighting [ foe zombieId Close; foe banditId Near ]

              let play = page current
              let after = play.Outcome.World
              Expect.equal after.Characters[zombieId].Life Dead "the mindless one falls"

              let events = play.Outcome.Events @ Combat.close after
              let count test = events |> List.filter test |> List.length
              Expect.equal (count ((=) (CombatantLeft(banditId, LeftHow.Fled)))) 1 "the bandit runs"
              Expect.equal (count _.IsFightEnded) 1 "one end"
              Expect.equal (count _.IsXpGained) current.Party.Length "XP once for each hero"

              let paid =
                  events
                  |> List.collect (function
                      | FoesPaid foes -> foes
                      | _ -> [])

              Expect.equal (List.sort paid) (List.sort [ zombieId; banditId ]) "both, once"
              Expect.isNone (Evolve.fold after (Combat.close after)).Combat "over"
          }

          test "a foe with more than half its HP is never struck dead: the fight goes on, unless it runs" {
              let wolfId, greyId = CharacterId "wolf", CharacterId "grey-wolf"

              let sword = World.itemsHeldBy miraId strong |> List.tryFind _.Kind.IsWeapon |> Option.map _.Id

              // Mira's blow kills the grey wolf; the other wolf has not been touched.
              let page wayOut hp =
                  let built, _ = apply strong [ npc "Grey Wolf" (Some "wolf") ]

                  let current =
                      Evolve.fold built [ AttitudeChanged(wolfId, Hostile); AttitudeChanged(greyId, Hostile) ]
                      |> withHp greyId 1
                      |> withHp wolfId hp
                      |> fun world ->
                          if wayOut then
                              world
                          else
                              { world with
                                  Locations = world.Locations |> Map.map (fun _ place -> { place with Exits = [] }) }
                      |> fighting [ foe wolfId Close; foe greyId Close ]

                  [ 1UL .. 40UL ]
                  |> List.map (fun seed ->
                      Combat.playRoundWith
                          None
                          seed
                          9
                          current
                          []
                          []
                          [ order miraId "strikes" (Attack(greyId, sword)); dodge bramId ]
                      |> Option.get
                      |> _.Outcome)
                  |> List.filter (fun outcome -> outcome.World.Characters[greyId].Life = Dead)

              let most = strong.Characters[wolfId].Hp.Max
              let lives (outcome: RoundOutcome) = outcome.World.Characters[wolfId].Life = Alive

              let over (outcome: RoundOutcome) = Combat.ending outcome.World outcome.World.Combat.Value |> Option.isSome

              let unhurt = page false most
              Expect.isNonEmpty unhurt "some blows land"
              Expect.all unhurt lives "the unhurt wolf is not struck dead"
              Expect.isFalse (unhurt |> List.exists over) "and the fight goes on"

              let hurt = page false (most / 2)
              Expect.exists hurt (fun outcome -> over outcome && not (lives outcome)) "one at half its HP falls"

              let running = page true most
              Expect.exists running (fun outcome -> over outcome && lives outcome) "with a way out the unhurt one runs"
          }

          test "the tries leave the story's own dice alone" {
              // The page beside the same round played by hand, with no tries before the foes' end.
              let current =
                  strong
                  |> withHp zombieId 1
                  |> withHp banditId 1
                  |> fighting [ foe zombieId Close; foe banditId Close ]

              let fight = current.Combat.Value

              let ends =
                  [ 1UL .. 20UL ]
                  |> List.map (fun seed ->
                      let given = [ dodge miraId; dodge bramId ]
                      let streamOf = Initiative.streams seed 9 fight
                      let chosen = FoeAi.foeOrders None streamOf current fight [] given
                      let all, _ = CombatOrders.withDefaults current fight [] (given @ chosen)
                      let round = Round.roundWith None streamOf Set.empty current all
                      let saves, broke = FoeAi.moraleWith None streamOf round.Demanded current round.World
                      let before = Evolve.fold round.World broke
                      let finish = FoeAi.overcome streamOf before before.Combat.Value

                      let played = (Combat.playRoundWith None seed 9 current [] [] given |> Option.get).Outcome
                      Expect.isTrue (Combat.decided None seed 9 before all) "sixty tries were played"
                      Expect.equal played.Rolls (round.Rolls @ saves) $"the same dice, seed {seed}"
                      Expect.equal played.Events (round.Events @ broke @ finish) $"the same end, seed {seed}"
                      finish |> List.filter (fun event -> event.IsCombatantLeft || event.IsAttitudeChanged))

              Expect.isGreaterThan (ends |> List.distinct).Length 1 "the bandit's end is drawn from those dice"
          } ]
