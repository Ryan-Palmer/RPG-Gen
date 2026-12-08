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
    let context: Decide.Ctx = { Rng = Rng.seeded 7UL; AttackedThisPage = Set.empty }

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

let world =
    function
    | "compass-beach" -> compassBeach.Value
    | "tam-nets" -> tamNets.Value
    | "bell-steps" -> bellSteps.Value
    | "greyhollow-gate" -> greyhollowGate.Value
    | other -> failwith $"no fixture '{other}'"
