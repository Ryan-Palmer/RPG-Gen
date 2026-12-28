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

          test "one that wants their money strikes as they leave" {
              let current = fight [ "Bandit", "bandit" ] [ banditId, FoeAim.Rob ] []
              let _, kind = foeOrders current leaving |> List.exactlyOne
              Expect.isTrue kind.IsAttack "as without an aim"
          } ]

let private gone (events: Event list) =
    events
    |> List.choose (function
        | CombatantLeft(who, LeftHow.Fled) -> Some who
        | _ -> None)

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

          test "code chooses for everybody but robbers" {
              for block in [ "wolf"; "zombie"; "ghoul"; "shadow" ] do
                  Expect.equal (named "Foe" block) [ FoeAim.Feed ] block

              for block in
                  [ "guard"
                    "commoner"
                    "cultist"
                    "ogre"
                    "scout"
                    "skeleton"
                    "animated-armor"
                    "goat"
                    "mule"
                    "riding-horse" ] do
                  Expect.equal (named "Foe" block) [ FoeAim.DriveOff ] block
          } ]

[<Tests>]
let tests =
    testList
        "what a foe wants (#399)"
        [ guardTests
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

              let aimed = Evolve.fold current [ FoeAimed(banditId, FoeAim.Rob) ]
              Expect.isEmpty (Aims.kinds aimed foes) "chosen already"
          }

          test "a round played with aims has them in its events, before anybody acts" {
              let current = fight [ "Bandit", "bandit"; "Thief", "bandit" ] [] []
              let wants = [ banditId, FoeAim.Rob; thiefId, FoeAim.Rob ]

              let played =
                  Combat.playRoundAnswered false wants RulingAnswers.none None 5UL 4 current [] [] [] |> Option.get

              Expect.equal
                  (played.Outcome.Events |> List.truncate 2)
                  [ FoeAimed(banditId, FoeAim.Rob); FoeAimed(thiefId, FoeAim.Rob) ]
                  "the whole gang's aim"
          }

          test "the chief speaks first, once as the fight begins" {
              let current =
                  fight
                      [ "Bandit", "bandit"; "Captain", "bandit-captain"; "Zombie", "zombie" ]
                      [ banditId, FoeAim.Rob
                        CharacterId "captain", FoeAim.DriveOff
                        CharacterId "zombie", FoeAim.Feed ]
                      []

              Expect.equal (speaker 0 [] [] current) (Some(CharacterId "captain")) "the chief"
              Expect.isNone (speaker 1 [] [] current) "a line was told, and nothing has changed"

              let fallen = [ LifeChanged(CharacterId "captain", Dead) ]
              Expect.equal (speaker 0 [] fallen current) (Some banditId) "the next, when the chief fell"
          }

          test "nobody speaks who cannot talk, or in a fight without aims" {
              Expect.isNone
                  (speaker 0 [] [] (fight [ "Zombie", "zombie" ] [ CharacterId "zombie", FoeAim.Feed ] []))
                  "a zombie"

              Expect.isNone (speaker 0 [] [] (fight [ "Bandit", "bandit" ] [] [])) "no aims"
          }

          test "a foe who lets the party go speaks once more; never a third line" {
              let guarded = fight [ "Bandit", "bandit" ] [ banditId, FoeAim.DriveOff ] []
              let left = [ PartyMoved(way, [ miraId; bramId ]) ]
              Expect.equal (speaker 1 leaving left guarded) (Some banditId) "the party goes"
              Expect.isNone (speaker 2 leaving left guarded) "two lines are enough"
          }

          test "a foe who gives up or runs says its line then, if nobody has spoken and nobody else is left to" {
              let gang =
                  fight
                      [ "Bandit", "bandit"; "Captain", "bandit-captain" ]
                      [ banditId, FoeAim.Rob; CharacterId "captain", FoeAim.Rob ]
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
