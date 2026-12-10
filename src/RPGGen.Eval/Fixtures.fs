/// Frozen worlds for the labelled sets: an opening plus a few deterministic setup ops. Frozen with the sets;
/// change only in their own commit.
module RPGGen.Eval.Fixtures

open RPGGen.Core
open RPGGen.Engine

let private npc name statBlock attitude : Op =
    CreateCharacter
        { Name = name
          Concept = name
          Visual = name
          Description = ""
          StatBlock = statBlock
          Attitude = attitude
          Place = Place "here"
          Carrying = [] }

let private thing name : Op =
    CreateItem
        { Name = name
          Description = ""
          Category = ItemCategory.Gear
          SrdKey = None
          ValueCp = None
          Destination = Destination "here"
          Quantity = 1 }

let private build (opening: Setup.OpeningSpec) (ops: Op list) =
    let events =
        match Setup.opening opening with
        | Ok events -> events
        | Error errors -> failwithf "fixture opening: %A" errors

    let opened = Evolve.fold Evolve.empty events

    let context: Decide.Ctx =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          MayStopFighting = Set.empty }

    match Decide.applyOps context opened ops with
    | world, _, [] -> world
    | _, _, rejected -> failwithf "fixture setup rejected: %A" rejected

let private compassBeach =
    lazy
        (build
            Samples.compass
            [ npc "Old Tam" (Some "commoner") Friendly
              npc "Wolf" (Some "wolf") Hostile
              thing "Iron Chest"
              SetTag(Item(ItemId "iron-chest"), "locked") ])

let private bellSteps =
    lazy
        (build
            Samples.drownedBell
            [ npc "Harbourmaster Corvo" (Some "noble") Indifferent
              npc "Customs Guard" (Some "guard") Indifferent
              thing "Sealed Reliquary"
              SetTag(Item(ItemId "sealed-reliquary"), "sealed") ])

let private greyhollowGate =
    lazy
        (build
            Samples.greyhollow
            [ npc "Goblin Lookout" (Some "goblin-warrior") Hostile
              thing "Rune Door"
              SetTag(Item(ItemId "rune-door"), "sealed") ])

/// Compass beach with one active quest, for the quest-ending items (added 8 Dec, its own commit).
let private tamNets =
    lazy
        (build
            Samples.compass
            [ npc "Old Tam" (Some "commoner") Friendly
              npc "Wolf" (Some "wolf") Hostile
              thing "Iron Chest"
              SetTag(Item(ItemId "iron-chest"), "locked")
              StartQuest("Old Tam's nets", "Find out what has been tearing Old Tam's nets") ])

// ---------- Mid-fight worlds for the fight orders set (#105; docs/combat-rounds.md §10) ----------
// Built from a literal FightBegan (initiative written out, highest first), not Combat.start's dice, so a change to
// the initiative streams cannot move a frozen fixture. Each is at round 2 (a round has been played), with a way to
// fall back. Foes of one stat block share an initiative, as Combat.start rolls them.

let private hostile name concept statBlock : Op =
    CreateCharacter
        { Name = name
          Concept = concept
          Visual = name
          Description = ""
          StatBlock = Some statBlock
          Attitude = Hostile
          Place = Place "here"
          Carrying = [] }

let private exitTo name : Op =
    CreateLocation
        { Name = name
          Description = name
          Visual = name
          ConnectTo = Some(Place "here")
          WayThere = "that way"
          WayBack = "back"
          PartyEntersNow = false }

let private partyAt id initiative =
    { Id = CharacterId id
      Side = PartySide
      Initiative = initiative
      Zone = None }

let private foeAt id initiative zone =
    { Id = CharacterId id
      Side = FoeSide
      Initiative = initiative
      Zone = Some zone }

let private fighting (order: Combatant list) (deathSaves: Map<CharacterId, DeathSaves>) (world: World) =
    Evolve.fold
        world
        [ FightBegan
              { Round = 2
                Order = order
                Timers = []
                DeathSaves = deathSaves
                StartedOnPage = 3 } ]

let private wolvesOrder =
    [ partyAt "mira" 17; foeAt "grey-wolf" 14 Close; foeAt "scarred-wolf" 14 Near; partyAt "bram" 9 ]

let private wolvesBeach =
    lazy
        (build
            Samples.compass
            [ npc "Old Tam" (Some "commoner") Friendly
              hostile "Grey Wolf" "a lean, hungry wolf" "wolf"
              hostile "Scarred Wolf" "a wolf with a torn ear" "wolf"
              exitTo "Old Ferry Landing" ])

/// Compass beach mid-fight: Mira and Bram against two wolves (one Close, one Near); Old Tam looks on.
let private wolvesFight = lazy (fighting wolvesOrder Map.empty wolvesBeach.Value)

/// The same fight with Mira down at 0 HP (Unconscious, Prone, no death saves yet): she cannot be given an order.
let private wolvesDown =
    lazy
        (let mira = CharacterId "mira"
         let beach = wolvesBeach.Value

         let downed =
             Evolve.fold
                 beach
                 (Decide.damage beach.Characters[mira] beach.Characters[mira].Hp.Current Piercing "a wolf's bite")

         fighting wolvesOrder (Map [ mira, { Successes = 0; Failures = 0 } ]) downed)

/// Greyhollow gate mid-fight: Hilde and Pip against a goblin archer (Far) and a goblin cutter (Close).
let private goblinsFight =
    lazy
        (build
            Samples.greyhollow
            [ hostile "Goblin Archer" "a goblin warrior with a shortbow" "goblin-warrior"
              hostile "Goblin Cutter" "a goblin warrior with a notched scimitar" "goblin-warrior"
              exitTo "The Stair Down" ]
         |> fighting
             [ partyAt "pip" 18
               foeAt "goblin-archer" 15 Far
               foeAt "goblin-cutter" 15 Close
               partyAt "hilde" 6 ]
             Map.empty)

/// Saint Orla's Steps mid-fight: Ysolde and Fenn against a knife bandit (Close) and a crossbow bandit (Near).
let private banditsFight =
    lazy
        (build
            Samples.drownedBell
            [ hostile "Knife Bandit" "a bandit with a scimitar" "bandit"
              hostile "Crossbow Bandit" "a bandit with a light crossbow" "bandit"
              exitTo "Canal Walk" ]
         |> fighting
             [ partyAt "fenn" 16
               foeAt "knife-bandit" 12 Close
               foeAt "crossbow-bandit" 12 Near
               partyAt "ysolde" 8 ]
             Map.empty)

/// The fight fixtures' names (for the set checks).
let fights = [ "wolves-fight"; "wolves-down"; "goblins-fight"; "bandits-fight" ]

let world =
    function
    | "compass-beach" -> compassBeach.Value
    | "tam-nets" -> tamNets.Value
    | "bell-steps" -> bellSteps.Value
    | "greyhollow-gate" -> greyhollowGate.Value
    | "wolves-fight" -> wolvesFight.Value
    | "wolves-down" -> wolvesDown.Value
    | "goblins-fight" -> goblinsFight.Value
    | "bandits-fight" -> banditsFight.Value
    | other -> failwith $"no fixture '{other}'"
