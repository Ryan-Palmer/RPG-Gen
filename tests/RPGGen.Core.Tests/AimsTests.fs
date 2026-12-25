/// What a foe's aim changes in a fight (#399, docs/design/foe-aims.md section 3).
module RPGGen.Core.Tests.AimsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, private bramId = CharacterId "mira", CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private banditId, private thiefId = CharacterId "bandit", CharacterId "thief"

let private one id side zone initiative =
    { Id = id
      Side = side
      Initiative = initiative
      Zone = zone }

/// The fixture's party against these foes, each Close, with these aims, then `events`.
let private fight (foes: (string * string) list) (aims: (CharacterId * FoeAim) list) (events: Event list) =
    let made, _ =
        foes
        |> List.filter (fun (name, _) -> name <> "Wolf")
        |> List.map (fun (name, block) -> npc name (Some block))
        |> apply world

    let ids = foes |> List.map (fun (name, _) -> CharacterId(name.ToLowerInvariant()))

    let order =
        [ one miraId PartySide None 20; one bramId PartySide None 19 ]
        @ (ids |> List.mapi (fun index id -> one id FoeSide (Some Close) (10 - index)))

    Evolve.fold
        made
        ((ids |> List.map (fun id -> AttitudeChanged(id, Hostile)))
         @ [ FightBegan
                 { Round = 1
                   Order = order
                   Timers = []
                   StartedOnPage = 3
                   Fled = None
                   Edges = None } ]
         @ List.map FoeAimed aims
         @ events)

let private fallen id =
    [ Damaged(
          id,
          9,
          Slashing,
          "a blade",
          { world.Characters[id].Hp with
              Current = 0 }
      )
      LifeChanged(id, Down)
      ConditionAdded(id, Unconscious, None)
      ConditionAdded(id, Prone, None) ]

let private combatOf (current: World) = current.Combat |> Option.defaultWith (fun () -> failtest "a fight is on")

let private way = (Commands.exits world).Head.To

let private order actor kind : PlannedAction =
    { Actor = actor
      Intent = "acts"
      Kind = kind }

let private foeOrders current orders =
    FoeAi.foeOrders None (Initiative.streams 5UL 4 (combatOf current)) current (combatOf current) [] orders
    |> List.map (fun order -> order.Actor, order.Kind)

let private play current orders =
    Combat.playRoundWith None 5UL 4 current [] [] orders
    |> Option.defaultWith (fun () -> failtest "a round is played")

let private leaving = [ order miraId (Flee way); order bramId (Flee way) ]

let private guardTests =
    let current = fight [ "Bandit", "bandit" ] [ banditId, FoeAim.DriveOff ] []

    testList
        "a foe that wants them gone"
        [ test "holds its blow when the party only leaves" {
              let _, kind = foeOrders current leaving |> List.exactlyOne
              Expect.isTrue kind.IsDodge "no blow"
              let played = play current leaving

              Expect.isFalse
                  (played.Outcome.Rolls |> List.exists _.IsAttacked)
                  "nobody is struck at, on its turn or as they go"

              Expect.equal played.Outcome.World.PartyLocation way "and they are gone"
          }

          test "strikes when a hero strikes and the party leaves" {
              let orders = [ order miraId (Flee way); order bramId (Attack(banditId, None)) ]
              let _, kind = foeOrders current orders |> List.exactlyOne
              Expect.isTrue kind.IsAttack "a blow for a blow"
          }

          test "strikes when nobody leaves" {
              let _, kind = foeOrders current [ order miraId (Dodge "waits") ] |> List.exactlyOne
              Expect.isTrue kind.IsAttack "the fight goes on"
          }

          test "one that means to kill strikes as they leave" {
              let current = fight [ "Bandit", "bandit" ] [ banditId, FoeAim.Kill ] []
              let _, kind = foeOrders current leaving |> List.exactlyOne
              Expect.isTrue kind.IsAttack "as without an aim"
          } ]

let private gone (events: Event list) =
    events
    |> List.choose (function
        | CombatantLeft(who, (LeftHow.Fled | LeftHow.Robbed)) -> Some who
        | _ -> None)

let private taken = List.filter<Event> _.IsPurseTaken

let private robTests =
    let gold id amount = GoldChanged(id, amount - world.Characters[id].Purse)
    let rich = fallen bramId @ [ gold bramId 7 ]

    /// The robber is hurt to half: only then they go for a purse.
    let hurt (current: World) =
        let hp = current.Characters[banditId].Hp
        let left = hp.Max / 2
        Evolve.fold current [ Damaged(banditId, hp.Max - left, Slashing, "a blade", { hp with Current = left }) ]

    let robbers events =
        fight [ "Bandit", "bandit"; "Thief", "bandit" ] [ banditId, FoeAim.Rob; thiefId, FoeAim.Kill ] events
        |> hurt

    let lone events = fight [ "Bandit", "bandit" ] [ banditId, FoeAim.Rob ] events |> hurt

    let next (current: World) = (play current [ order miraId (Dodge "waits") ]).Outcome

    /// The round after the gold was taken: the robber is about to run.
    let loaded current = Evolve.fold current [ PurseTaken(banditId, bramId, 7) ]

    let paid (events: Event list) =
        events
        |> List.choose (function
            | FoesPaid foes -> Some foes
            | _ -> None)

    let slain current = Evolve.fold current [ LifeChanged(banditId, Dead) ]

    testList
        "a robber"
        [ test "takes the fallen hero's gold instead of a blow, and is still there" {
              let current = robbers rich
              let kinds = foeOrders current [] |> Map.ofList
              Expect.isTrue kinds[banditId].IsNoRoll "the robber goes for the purse"
              Expect.isTrue kinds[thiefId].IsAttack "the other strikes"
              let outcome = next current
              Expect.equal (taken outcome.Events) [ PurseTaken(banditId, bramId, 7) ] "all of it"
              Expect.isEmpty (gone outcome.Events) "nobody has left"

              Expect.equal
                  (outcome.Turns |> List.find (fst >> (=) banditId) |> snd)
                  [ Unrolled banditId ]
                  "the turn is played, with no die"

              let after = outcome.World
              Expect.equal after.Characters[bramId].Purse 0 "the purse is empty"
              let had = current.Characters[banditId].Purse
              Expect.equal after.Characters[banditId].Purse (had + 7) "the robber has it"
              Expect.equal (Aims.of' after banditId) (Some FoeAim.GetAway) "and means to be gone"
              Expect.equal (Invariants.check current after) [] "the invariants"
          }

          test "runs the turn after, by a way the party can see; the others fight on" {
              let current = loaded (robbers rich)
              let kinds = foeOrders current [] |> Map.ofList
              Expect.isTrue kinds[banditId].IsNoRoll "no blow: it runs"
              Expect.isTrue kinds[thiefId].IsAttack "the other strikes"
              let outcome = next current
              Expect.contains outcome.Events (CombatantLeft(banditId, LeftHow.Robbed)) "away"
              let place = outcome.World.Characters[banditId].Location

              Expect.isTrue
                  (Commands.exits current |> List.exists (fun exit -> exit.To = place))
                  "where the party can follow"
          }

          test "felled in the round it would run, it does not get away, and the gold is the hero's again" {
              let before = loaded (lone rich)
              let after = slain before
              Expect.isEmpty (Aims.settled before after) "a dead robber goes nowhere"
              let closing = Combat.close after
              Expect.contains closing (PurseReturned(banditId, bramId, 7)) "given back"
              Expect.equal (paid closing) [ [ banditId ] ] "and the robber is paid for"
              let over = Evolve.fold after closing
              Expect.equal over.Characters[bramId].Purse 7 "all of it"
              Expect.isTrue over.Stolen.IsEmpty "nothing is owed"
          }

          test "pays no XP for getting away; caught and beaten later, the full sum once and the gold back" {
              let away = (next (loaded (lone rich))).World
              let closing = Combat.close away
              Expect.contains closing (FightEnded FightEnd.Routed) "nobody is left to fight"
              Expect.isEmpty (paid closing) "nothing for being robbed"
              Expect.isFalse (closing |> List.exists _.IsXpGained) "nor any XP"
              let over = Evolve.fold away closing
              Expect.isTrue (over.Stolen.ContainsKey banditId) "the log knows whose gold it is"

              let again =
                  Evolve.fold
                      over
                      [ PartyMoved(over.Characters[banditId].Location, over.Party)
                        FightBegan
                            { Round = 1
                              Order = [ one miraId PartySide None 20; one banditId FoeSide (Some Close) 10 ]
                              Timers = []
                              StartedOnPage = 9
                              Fled = None
                              Edges = None } ]

              Expect.equal
                  (Aims.given again [ banditId, FoeAim.Rob ])
                  [ FoeAimed(banditId, FoeAim.Kill) ]
                  "it has what it came for"

              let caught = slain again
              let last = Combat.close caught
              Expect.equal (paid last) [ [ banditId ] ] "beaten, and paid for"
              Expect.contains last (PurseReturned(banditId, bramId, 7)) "with the gold"
              Expect.isEmpty (Xp.awardFightXp (Evolve.fold caught last) [ banditId ]) "once"
          }

          test "whose nerve breaks with the gold has got away with it" {
              let before = loaded (lone (ZoneChanged(banditId, Near) :: rich))
              let hp = before.Characters[banditId].Hp

              let hurt =
                  Evolve.fold before [ Damaged(banditId, hp.Max, Slashing, "a blade", { hp with Current = 1 }) ]

              let _, events = FoeAi.moraleWith None (fun _ -> Rng.fixedRolls [ 1 ]) [ banditId ] before hurt
              Expect.contains events (CombatantLeft(banditId, LeftHow.Robbed)) "away with the gold, and unpaid for"
          }

          test "finds an empty purse, and fights on" {
              let current = lone (fallen bramId @ [ gold bramId 0 ])
              Expect.isNone (Aims.robbery current (combatOf current)) "nothing to take"
              Expect.all (foeOrders current [] |> List.map snd) _.IsAttack "a blow"
          }

          test "in good health strikes, though a hero lies there with gold" {
              let current = fight [ "Bandit", "bandit" ] [ banditId, FoeAim.Rob ] rich
              Expect.isNone (Aims.robbery current (combatOf current)) "it goes well: no purse yet"
              Expect.all (foeOrders current [] |> List.map snd) _.IsAttack "a blow"
          }

          test "has the gold by code alone: the answer's own order for the same sum is dropped" {
              let current = loaded (lone rich)

              let same =
                  [ ChangeGold(bramId, 7); ChangeGold(miraId, 7); ChangeGold(banditId, -7); ChangeGold(bramId, -7) ]

              let other = [ ChangeGold(bramId, 3); ChangeGold(CharacterId "innkeeper", 7) ]

              Expect.equal
                  (Aims.dropPurse (combatOf current) current (same @ other))
                  (other, same)
                  "only that sum, theirs or the robber's"

              Expect.equal (Aims.dropPurse (combatOf current) (lone rich) same) (same, []) "nothing was taken"

              let another =
                  { combatOf current with
                      Order = (combatOf current).Order |> List.filter (fun one -> one.Id <> banditId) }

              Expect.equal (Aims.dropPurse another current same) (same, []) "the robber is not in this fight"
          }

          test "strikes as before while every hero is up" {
              Expect.all (foeOrders (robbers [ gold bramId 7 ]) [] |> List.map snd) _.IsAttack "blows"
          }

          test "takes nothing when nobody stands: that page is the aftermath's" {
              let current = robbers (rich @ fallen miraId)
              Expect.isNone (Aims.robbery current (combatOf current)) "nobody is left to follow them"
          }

          test "with no way out takes nothing, and with the gold in hand fights on" {
              let shut (current: World) =
                  { current with
                      Locations = world.Locations |> Map.map (fun _ place -> { place with Exits = [] }) }

              let current = shut (robbers rich)
              Expect.isNone (Aims.robbery current (combatOf current)) "nowhere to run"
              Expect.all (foeOrders (shut (loaded (lone rich))) [] |> List.map snd) _.IsAttack "cornered"
          }

          test "takes nothing once the hero is up again, or when felled in the same round" {
              let before = robbers rich
              Expect.isEmpty (Aims.settled before (Evolve.fold before [ LifeChanged(bramId, Alive) ])) "the hero is up"
              Expect.isEmpty (Aims.settled before (slain before)) "a dead robber robs nobody"
          } ]

let private beastTests =
    let bloody (current: World) =
        let hp = current.Characters[wolfId].Hp

        Evolve.fold current [ Damaged(wolfId, hp.Max, Slashing, "a blade", { hp with Current = hp.Max / 2 }) ]

    let morale aims =
        let before = fight [ "Wolf", "wolf" ] aims []
        FoeAi.moraleWith None (fun _ -> Rng.fixedRolls [ 20 ]) [] before (bloody before)

    testList
        "a hungry beast"
        [ test "leaves when it is bloodied, with no save" {
              let rolls, events = morale [ wolfId, FoeAim.Feed ]
              Expect.isEmpty rolls "no save"
              Expect.equal (gone events) [ wolfId ] "it is gone"
          }

          test "without the aim it saves, and may stay" {
              let rolls, events = morale []
              Expect.hasLength rolls 1 "a save"
              Expect.isEmpty events "it holds"
          }

          test "the mindless hunger too, and fight on however badly hurt" {
              let zombie = CharacterId "zombie"
              let before = fight [ "Zombie", "zombie" ] [ zombie, FoeAim.Feed ] []
              let hp = before.Characters[zombie].Hp

              let after =
                  Evolve.fold before [ Damaged(zombie, hp.Max - 1, Slashing, "a blade", { hp with Current = 1 }) ]

              let _, events = FoeAi.moraleWith None (fun _ -> Rng.fixedRolls [ 1 ]) [] before after
              Expect.isEmpty events "no beast's fear"
          }

          test "unhurt it fights on" {
              let before = fight [ "Wolf", "wolf" ] [ wolfId, FoeAim.Feed ] []
              let _, events = FoeAi.moraleWith None (fun _ -> Rng.fixedRolls [ 1 ]) [] before before
              Expect.isEmpty events "nothing makes it leave"
          } ]

let private listTests =
    let named name block =
        (fight [ name, block ] [] []).Characters[CharacterId(name.ToLowerInvariant())] |> Aims.mayWant

    testList
        "what a foe may want"
        [ test "robbing is for those who live by it" {
              for block in [ "bandit"; "bandit-captain"; "goblin-warrior" ] do
                  Expect.contains (named "Foe" block) FoeAim.Rob block

              for block in [ "guard"; "commoner"; "cultist"; "zombie"; "scout" ] do
                  Expect.isFalse (named "Foe" block |> List.exists _.IsRob) block
          }

          test "one foe a fight robs, the least of those who would" {
              let world =
                  fight [ "Chief", "bandit-captain"; "Bandit", "bandit"; "Thief", "bandit"; "Sentry", "guard" ] [] []

              let rob = FoeAim.Rob

              Expect.equal
                  ([ "chief"; "bandit"; "thief"; "sentry" ]
                   |> List.map (fun foe -> CharacterId foe, rob)
                   |> Aims.given world)
                  [ FoeAimed(CharacterId "chief", FoeAim.Kill)
                    FoeAimed(CharacterId "bandit", rob)
                    FoeAimed(CharacterId "thief", FoeAim.Kill)
                    FoeAimed(CharacterId "sentry", FoeAim.Kill) ]
                  "the captain fights on, and a guard is no robber"
          }

          test "code chooses for everybody but robbers" {
              for block in [ "wolf"; "zombie"; "ghoul"; "shadow" ] do
                  Expect.equal (named "Foe" block) [ FoeAim.Feed ] block

              for block in [ "guard"; "commoner"; "cultist"; "ogre"; "scout"; "skeleton"; "animated-armor" ] do
                  Expect.equal (named "Foe" block) [ FoeAim.DriveOff ] block
          } ]

[<Tests>]
let tests =
    testList
        "what a foe wants (#399)"
        [ guardTests
          robTests
          beastTests
          listTests
          test "an aim ends with the fight" {
              let current = fight [ "Bandit", "bandit" ] [ banditId, FoeAim.DriveOff ] []
              Expect.equal (Aims.of' current banditId) (Some FoeAim.DriveOff) "kept"
              Expect.isEmpty (Evolve.fold current [ FightEnded FightEnd.Won ]).FoeAims "gone"
          } ]

/// Who gives an aim, and who speaks (sections 4 and 9).
[<Tests>]
let choiceTests =
    let foe name block = (fight [ name, block ] [] []).Characters[CharacterId(name.ToLowerInvariant())]

    let speaker lines orders events (before: World) =
        Aims.speaker before (Evolve.fold before events) (combatOf before) orders events lines
        |> Option.map _.Id

    testList
        "who wants what, and who says so (#399)"
        [ test "the aim that both orders put first is taken; an unclear answer never robs" {
              /// One order of the question: the list as asked, and the odds of its letters.
              let order aims odds = aims, Some(Map.ofList (List.zip (Creatures.letters (List.length aims)) odds))
              let aims = Aims.mayWant (foe "Bandit" "bandit")
              let turned = List.rev aims
              Expect.equal (Aims.chosen [ order aims [ 0.9; 0.1 ]; order turned [ 0.1; 0.9 ] ]) FoeAim.Rob "both"
              Expect.equal (Aims.chosen [ order aims [ 0.9; 0.1 ]; order turned [ 0.9; 0.1 ] ]) FoeAim.DriveOff "split"
              Expect.equal (Aims.chosen [ aims, None; turned, None ]) FoeAim.DriveOff "a failed call"
          }

          test "each kind is asked about once, and nobody once the fight has aims" {
              let current = fight [ "Bandit", "bandit"; "Thief", "bandit"; "Guard", "guard" ] [] []
              let foes = [ banditId; thiefId; CharacterId "guard" ]

              Expect.equal
                  (Aims.kinds current foes |> List.map (List.map _.Id))
                  [ [ banditId; thiefId ]; [ CharacterId "guard" ] ]
                  "two kinds"

              let aimed = Evolve.fold current [ FoeAimed(banditId, FoeAim.Kill) ]
              Expect.isEmpty (Aims.kinds aimed foes) "chosen already"
          }

          test "a round played with aims has them in its events, before anybody acts" {
              let current = fight [ "Bandit", "bandit"; "Thief", "bandit" ] [] []
              let wants = [ banditId, FoeAim.Rob; thiefId, FoeAim.Rob ]

              let played = Combat.playRoundAnswered wants RulingAnswers.none None 5UL 4 current [] [] [] |> Option.get

              Expect.equal
                  (played.Outcome.Events |> List.truncate 2)
                  [ FoeAimed(banditId, FoeAim.Rob); FoeAimed(thiefId, FoeAim.Kill) ]
                  "one robs"

              Expect.equal played.Wants wants "the page tells what the gang wants"
          }

          test "the chief speaks first, once as the fight begins" {
              let current =
                  fight
                      [ "Bandit", "bandit"; "Captain", "bandit-captain"; "Zombie", "zombie" ]
                      [ banditId, FoeAim.Rob
                        CharacterId "captain", FoeAim.Kill
                        CharacterId "zombie", FoeAim.DriveOff ]
                      []

              Expect.equal (speaker 0 [] [] current) (Some(CharacterId "captain")) "the chief"
              Expect.isNone (speaker 1 [] [] current) "a line was told, and nothing has changed"

              let fallen = [ LifeChanged(CharacterId "captain", Dead) ]
              Expect.equal (speaker 0 [] fallen current) (Some banditId) "the next, when the chief fell"
          }

          test "nobody speaks who cannot talk, or in a fight without aims" {
              Expect.isNone
                  (speaker 0 [] [] (fight [ "Zombie", "zombie" ] [ CharacterId "zombie", FoeAim.DriveOff ] []))
                  "a zombie"

              Expect.isNone (speaker 0 [] [] (fight [ "Bandit", "bandit" ] [] [])) "no aims"
          }

          test "the robber speaks as they take the purse, and a foe who lets the party go; never a third line" {
              let robbed =
                  fight [ "Bandit", "bandit"; "Captain", "bandit-captain" ] [ banditId, FoeAim.Rob ] (fallen bramId)

              let taken = [ PurseTaken(banditId, bramId, 7) ]
              Expect.equal (speaker 1 [] taken robbed) (Some banditId) "the robber, not the chief"
              Expect.isNone (speaker 2 [] taken robbed) "two lines are enough"

              let guarded = fight [ "Bandit", "bandit" ] [ banditId, FoeAim.DriveOff ] []

              Expect.equal
                  (speaker 1 leaving [ PartyMoved(way, [ miraId; bramId ]) ] guarded)
                  (Some banditId)
                  "the party goes"
          }

          test "a foe who gives up or runs says its line then, if nobody has spoken and nobody else is left to" {
              let gang =
                  fight
                      [ "Bandit", "bandit"; "Captain", "bandit-captain" ]
                      [ banditId, FoeAim.Rob; CharacterId "captain", FoeAim.Kill ]
                      []

              let alone name block = fight [ name, block ] [ CharacterId(name.ToLowerInvariant()), FoeAim.DriveOff ] []
              let yields who = [ AttitudeChanged(CharacterId who, Indifferent) ]
              let runs who = [ CombatantLeft(CharacterId who, LeftHow.Fled); CharacterMoved(CharacterId who, way) ]

              let bandit = alone "Bandit" "bandit"
              Expect.equal (speaker 0 [] (yields "bandit") bandit) (Some banditId) "it gives up"
              Expect.equal (speaker 0 [] (runs "bandit") bandit) (Some banditId) "it runs"
              Expect.isNone (speaker 1 [] (yields "bandit") bandit) "it has spoken"
              Expect.isNone (speaker 0 [] (runs "wolf") (alone "Wolf" "wolf")) "a wolf does not talk"
              Expect.equal (speaker 0 [] (yields "captain") gang) (Some banditId) "one who fights on goes first"
              Expect.isNone (speaker 0 [] [ LifeChanged(banditId, Dead) ] bandit) "the dead say nothing"
          } ]
