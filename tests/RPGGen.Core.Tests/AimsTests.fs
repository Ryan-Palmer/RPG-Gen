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
    testList
        "a foe that wants them gone"
        [ for aim in [ FoeAim.Guard; FoeAim.DriveOff ] do
              let current = fight [ "Bandit", "bandit" ] [ banditId, aim ] []

              test $"{aim}: holds its blow when the party only leaves" {
                  let _, kind = foeOrders current leaving |> List.exactlyOne
                  Expect.isTrue kind.IsDodge "no blow"
                  let played = play current leaving

                  Expect.isFalse
                      (played.Outcome.Rolls |> List.exists _.IsAttacked)
                      "nobody is struck at, on its turn or as they go"

                  Expect.equal played.Outcome.World.PartyLocation way "and they are gone"
              }

              test $"{aim}: strikes when a hero strikes and the party leaves" {
                  let orders = [ order miraId (Flee way); order bramId (Attack(banditId, None)) ]
                  let _, kind = foeOrders current orders |> List.exactlyOne
                  Expect.isTrue kind.IsAttack "a blow for a blow"
              }

              test $"{aim}: strikes when nobody leaves" {
                  let _, kind = foeOrders current [ order miraId (Dodge "waits") ] |> List.exactlyOne
                  Expect.isTrue kind.IsAttack "the fight goes on"
              }

          test "one that means to kill strikes as they leave" {
              let current = fight [ "Bandit", "bandit" ] [ banditId, FoeAim.Kill ] []
              let _, kind = foeOrders current leaving |> List.exactlyOne
              Expect.isTrue kind.IsAttack "as without an aim"
          } ]

let private taken (events: Event list) =
    events
    |> List.choose (function
        | ItemTransferred(item, HeldBy who) -> Some(item, who)
        | _ -> None)

let private gone (events: Event list) =
    events
    |> List.choose (function
        | CombatantLeft(who, (LeftHow.Fled | LeftHow.Robbed)) -> Some who
        | _ -> None)

let private robTests =
    let robbers loot events =
        fight [ "Bandit", "bandit"; "Thief", "bandit" ] [ banditId, FoeAim.Rob loot; thiefId, FoeAim.Rob loot ] events

    testList
        "a robber"
        [ test "takes the fallen hero's weapon instead of a blow, and leaves with it; the others fight on" {
              let current = robbers Loot.Weapon (fallen bramId)

              let inHand =
                  Aims.lootOf Loot.Weapon current current.Characters[bramId]
                  |> Option.map (function
                      | Aims.Thing item -> item.Id
                      | Aims.Gold _ -> failtest "no gold")
                  |> Option.get

              let kinds = foeOrders current [] |> Map.ofList
              Expect.isTrue kinds[banditId].IsNoRoll "the first goes for the fallen"
              Expect.isTrue kinds[thiefId].IsAttack "the other strikes"

              let played = play current [ order miraId (Dodge "waits") ]
              Expect.equal (taken played.Outcome.Events) [ inHand, banditId ] "the weapon in hand"
              Expect.equal (gone played.Outcome.Events) [ banditId ] "one runs"

              Expect.equal
                  (played.Outcome.Turns |> List.find (fst >> (=) banditId) |> snd)
                  [ Unrolled banditId ]
                  "the robber's turn is played, with no die"

              let after = played.Outcome.World
              Expect.isFalse (after.Characters[bramId].Equipped.Contains inHand) "it is no longer in the hand"

              Expect.isTrue
                  (Commands.exits current |> List.exists (fun exit -> exit.To = after.Characters[banditId].Location))
                  "by a way the party can see"

              Expect.equal (Invariants.check current after) [] "the invariants"
          }

          test "pays no XP for getting away, and the full sum once when beaten later" {
              let alone =
                  fight
                      [ "Bandit", "bandit" ]
                      [ banditId, FoeAim.Rob Loot.Spare ]
                      (fallen bramId @ [ GoldChanged(bramId, 7) ])

              let robbed = (play alone [ order miraId (Dodge "waits") ]).Outcome.World
              let closing = Combat.close robbed
              Expect.contains closing (FightEnded FightEnd.Routed) "nobody is left to fight"

              let paid (events: Event list) =
                  events
                  |> List.choose (function
                      | FoesPaid foes -> Some foes
                      | _ -> None)

              Expect.isEmpty (paid closing) "nothing for being robbed"
              Expect.isFalse (closing |> List.exists _.IsXpGained) "nor any XP"

              let caught =
                  Evolve.fold
                      robbed
                      (closing
                       @ [ PartyMoved(robbed.Characters[banditId].Location, robbed.Party)
                           FightBegan
                               { Round = 1
                                 Order = [ one miraId PartySide None 20; one banditId FoeSide (Some Close) 10 ]
                                 Timers = []
                                 StartedOnPage = 9
                                 Fled = None
                                 Edges = None }
                           LifeChanged(banditId, Dead) ])

              Expect.equal (paid (Combat.close caught)) [ [ banditId ] ] "beaten, and paid for"
              let after = Evolve.fold caught (Combat.close caught)
              Expect.isEmpty (Xp.awardFightXp after [ banditId ]) "once"
          }

          test "keeps the weapon with them in the next place: the party can go there and take it back" {
              let current = fight [ "Bandit", "bandit" ] [ banditId, FoeAim.Rob Loot.Weapon ] (fallen bramId)

              let played = play current [ order miraId (Dodge "waits") ]
              let stolen, robber = taken played.Outcome.Events |> List.exactlyOne
              let over = Evolve.fold played.Outcome.World (Combat.close played.Outcome.World)
              Expect.isNone over.Combat "the fight is over"

              let caught =
                  Evolve.fold
                      over
                      [ PartyMoved(over.Characters[robber].Location, over.Party); LifeChanged(robber, Dead) ]

              let after, _ = apply caught [ TransferItem(stolen, Destination "mira") ]
              Expect.equal after.Items[stolen].Holder (HeldBy miraId) "it is theirs again"
          }

          test "that takes no weapon takes the gold first, then a thing that is no weapon or armour" {
              let current = robbers Loot.Spare (fallen bramId @ [ GoldChanged(bramId, 7) ])
              let purse = current.Characters[bramId].Purse
              let after = (play current [ order miraId (Dodge "waits") ]).Outcome.World
              Expect.equal after.Characters[bramId].Purse 0 "the gold is gone"

              Expect.equal
                  (after.Characters[banditId].Purse - current.Characters[banditId].Purse)
                  purse
                  "the robber has it"

              let poor, _ =
                  apply
                      (Evolve.fold current [ GoldChanged(bramId, -purse) ])
                      [ CreateItem
                            { Name = "Brass Whistle"
                              Description = ""
                              Category = ItemCategory.Gear
                              SrdKey = None
                              Worth = None
                              Destination = Destination "bram"
                              Quantity = 1 } ]

              let onlyWhistle =
                  { poor with
                      Items =
                          poor.Items
                          |> Map.filter (fun _ item ->
                              item.Name = "Brass Whistle" || item.Kind.IsWeapon || item.Kind.IsArmor) }

              match Aims.lootOf Loot.Spare onlyWhistle onlyWhistle.Characters[bramId] with
              | Some(Aims.Thing item) -> Expect.equal item.Name "Brass Whistle" "never a weapon or armour"
              | other -> failtestf "%A" other
          }

          test "strikes as before while every hero is up" {
              Expect.all (foeOrders (robbers Loot.Weapon []) [] |> List.map snd) _.IsAttack "blows"
          }

          test "takes nothing when nobody stands: that page is the aftermath's" {
              let current = robbers Loot.Weapon (fallen bramId @ fallen miraId)
              Expect.isNone (Aims.robbery current (combatOf current)) "nobody is left to follow them"
          }

          test "takes nothing with no way out" {
              let shut =
                  { robbers Loot.Weapon (fallen bramId) with
                      Locations = world.Locations |> Map.map (fun _ place -> { place with Exits = [] }) }

              Expect.isNone (Aims.robbery shut (combatOf shut)) "nowhere to run"
          }

          test "takes nothing once the hero is up again" {
              let before = robbers Loot.Weapon (fallen bramId)
              let after = Evolve.fold before [ LifeChanged(bramId, Alive) ]
              Expect.isEmpty (Aims.robbed before after) "the hero has it still"
          }

          test "takes nothing when felled in the same round" {
              let before = robbers Loot.Weapon (fallen bramId)
              let after = Evolve.fold before [ LifeChanged(banditId, Dead) ]
              Expect.isEmpty (Aims.robbed before after) "a dead robber robs nobody"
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

          test "unhurt it fights on" {
              let before = fight [ "Wolf", "wolf" ] [ wolfId, FoeAim.Feed ] []
              let _, events = FoeAi.moraleWith None (fun _ -> Rng.fixedRolls [ 1 ]) [] before before
              Expect.isEmpty events "nothing makes it leave"
          } ]

let private listTests =
    let named name block =
        (fight [ name, block ] [] []).Characters[CharacterId(name.ToLowerInvariant())]
        |> Aims.mayWant Loot.Spare

    testList
        "what a foe may want"
        [ test "robbing is for those who live by it" {
              for block in [ "bandit"; "bandit-captain"; "goblin-warrior" ] do
                  Expect.contains (named "Foe" block) (FoeAim.Rob Loot.Spare) block

              for block in [ "guard"; "commoner"; "cultist"; "zombie"; "scout" ] do
                  Expect.isFalse (named "Foe" block |> List.exists _.IsRob) block
          }

          test "one foe a fight robs, the least of those who would" {
              let world =
                  fight [ "Chief", "bandit-captain"; "Bandit", "bandit"; "Thief", "bandit"; "Sentry", "guard" ] [] []

              let rob = FoeAim.Rob Loot.Spare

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

          test "a beast only eats" { Expect.equal (named "Grey" "wolf") [ FoeAim.Feed ] "no choice" } ]

[<Tests>]
let tests =
    testList
        "what a foe wants (#399)"
        [ guardTests
          robTests
          beastTests
          listTests
          test "an aim ends with the fight" {
              let current = fight [ "Bandit", "bandit" ] [ banditId, FoeAim.Guard ] []
              Expect.equal (Aims.of' current banditId) (Some FoeAim.Guard) "kept"
              Expect.isEmpty (Evolve.fold current [ FightEnded FightEnd.Won ]).FoeAims "gone"
          } ]
