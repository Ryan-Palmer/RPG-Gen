/// Frozen worlds for the labelled sets: an opening plus a few deterministic setup ops. Frozen with the sets;
/// change only in their own commit.
module RPGGen.Eval.Fixtures

open System.IO
open RPGGen.Core
open RPGGen.Engine

let private npc pronouns name statBlock attitude : Op =
    CreateCharacter
        { Name = name
          Pronouns = Some pronouns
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
          Worth = None
          Destination = Destination "here"
          Quantity = 1 }

let private build (opening: Setup.OpeningSpec) (ops: Op list) =
    let events =
        match Setup.opening opening with
        | Ok events -> events
        | Error errors -> failwithf "fixture opening: %A" errors

    let opened = Evolve.fold Evolve.empty events

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    match Decide.applyOps context opened ops with
    | world, _, [] -> world
    | _, _, rejected -> failwithf "fixture setup rejected: %A" rejected

let private compassBeach =
    lazy
        (build
            Samples.compass
            [ npc Pronouns.He "Old Tam" (Some "commoner") Friendly
              npc Pronouns.It "Wolf" (Some "wolf") Hostile
              thing "Iron Chest"
              SetTag(Item(ItemId "iron-chest"), "locked") ])

let private bellSteps =
    lazy
        (build
            Samples.drownedBell
            [ npc Pronouns.He "Harbourmaster Corvo" (Some "noble") Indifferent
              npc Pronouns.He "Customs Guard" (Some "guard") Indifferent
              thing "Sealed Reliquary"
              SetTag(Item(ItemId "sealed-reliquary"), "sealed") ])

let private greyhollowGate =
    lazy
        (build
            Samples.greyhollow
            [ npc Pronouns.It "Goblin Lookout" (Some "goblin-warrior") Hostile
              thing "Rune Door"
              SetTag(Item(ItemId "rune-door"), "sealed") ])

/// Compass beach with one active quest, for the quest-ending items (added 8 Dec, its own commit).
let private tamNets =
    lazy
        (build
            Samples.compass
            [ npc Pronouns.He "Old Tam" (Some "commoner") Friendly
              npc Pronouns.It "Wolf" (Some "wolf") Hostile
              thing "Iron Chest"
              SetTag(Item(ItemId "iron-chest"), "locked")
              StartQuest("Old Tam's nets", "Find out what has been tearing Old Tam's nets") ])

// ---------- Mid-fight worlds for the fight orders set (#105; docs/combat-rounds.md §10) ----------
// Built from a literal FightBegan (initiative written out, highest first), not Initiative.start's dice, so a change to
// the initiative streams cannot move a frozen fixture. Each is at round 2 (a round has been played), with a way to
// fall back. Foes of one stat block share an initiative, as Initiative.start rolls them.

let private hostile pronouns name concept statBlock : Op =
    CreateCharacter
        { Name = name
          Pronouns = Some pronouns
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

let private fighting (order: Combatant list) (world: World) =
    Evolve.fold
        world
        [ FightBegan
              { Round = 2
                Order = order
                Timers = []
                StartedOnPage = 3
                Fled = None
                Edges = None } ]

let private wolvesOrder =
    [ partyAt "mira" 17; foeAt "grey-wolf" 14 Close; foeAt "scarred-wolf" 14 Near; partyAt "bram" 9 ]

let private wolvesBeach =
    lazy
        (build
            Samples.compass
            [ npc Pronouns.He "Old Tam" (Some "commoner") Friendly
              hostile Pronouns.It "Grey Wolf" "a lean, hungry wolf" "wolf"
              hostile Pronouns.It "Scarred Wolf" "a wolf with a torn ear" "wolf"
              exitTo "Old Ferry Landing" ])

/// Compass beach mid-fight: Mira and Bram against two wolves (one Close, one Near); Old Tam looks on.
let private wolvesFight = lazy (fighting wolvesOrder wolvesBeach.Value)

/// The same fight with Mira down at 0 HP (Unconscious, Prone, no death saves yet: 0/0): she cannot be given an order.
let private wolvesDown =
    lazy
        (let mira = CharacterId "mira"
         let beach = wolvesBeach.Value

         let downed =
             Evolve.fold
                 beach
                 (Harm.damage beach.Characters[mira] beach.Characters[mira].Hp.Current Piercing "a wolf's bite")

         fighting wolvesOrder downed)

/// Greyhollow gate mid-fight: Hilde and Pip against a goblin archer (Far) and a goblin cutter (Close).
let private goblinsFight =
    lazy
        (build
            Samples.greyhollow
            [ hostile Pronouns.It "Goblin Archer" "a goblin warrior with a shortbow" "goblin-warrior"
              hostile Pronouns.It "Goblin Cutter" "a goblin warrior with a notched scimitar" "goblin-warrior"
              exitTo "The Stair Down" ]
         |> fighting
             [ partyAt "pip" 18
               foeAt "goblin-archer" 15 Far
               foeAt "goblin-cutter" 15 Close
               partyAt "hilde" 6 ])

/// Saint Orla's Steps mid-fight: Ysolde and Fenn against a knife bandit (Close) and a crossbow bandit (Near).
let private banditsFight =
    lazy
        (build
            Samples.drownedBell
            [ hostile Pronouns.He "Knife Bandit" "a bandit with a scimitar" "bandit"
              hostile Pronouns.He "Crossbow Bandit" "a bandit with a light crossbow" "bandit"
              exitTo "Canal Walk" ]
         |> fighting
             [ partyAt "fenn" 16
               foeAt "knife-bandit" 12 Close
               foeAt "crossbow-bandit" 12 Near
               partyAt "ysolde" 8 ])

// ---------- A level 3 party for the class feature sets (#27; docs/design/class-features.md section 5) ----------
// The sample parties are level 1 and have no barbarian, bard or monk, so their sets cannot ask for most features.

let private member' name pronouns concept classKey (str, dex, con, int, wis, cha) skills gear : Setup.PcSpec =
    { Name = name
      Pronouns = Some pronouns
      Concept = concept
      Visual = concept
      Description = "road-worn"
      Class = classKey
      Abilities =
        { Str = str
          Dex = dex
          Con = con
          Int = int
          Wis = wis
          Cha = cha }
      Skills = skills
      Expertise = []
      Gear =
        gear
        |> List.map (fun (name, kind, equip) ->
            { Name = name
              Kind = kind
              Count = 1
              Equip = equip })
      GoldGp = 10 }

let private lanternOpening: Setup.OpeningSpec =
    { Bible =
        { Title = "The Lantern Road"
          Genre = "a pilgrim road through wolf country"
          Tone = "weary, kind, watchful"
          Magic = "the gods answer prayer; old songs have power"
          Limits = "no flying; the dead stay dead"
          ArtStyle = "engraving" }
      StartName = "The Toll Bridge"
      StartDescription = "A stone bridge over a cold river, with a toll hut at its near end and dark pines beyond."
      StartVisual = "an old stone bridge, a toll hut, dark pines"
      Party =
        [ member'
              "Korga"
              Pronouns.She
              "a blunt hill barbarian"
              "barbarian"
              (16, 13, 15, 8, 12, 10)
              [ Athletics; Survival ]
              [ "Greataxe", Weapon "greataxe", true; "Handaxe", Weapon "handaxe", false ]
          member'
              "Lysa"
              Pronouns.She
              "a travelling bard with a quick tongue"
              "bard"
              (8, 14, 12, 13, 10, 16)
              [ Performance; Persuasion; Insight ]
              [ "Rapier", Weapon "rapier", true
                "Leather Armor", Armor "leather-armor", true
                "Lute", Gear, false ]
          member'
              "Odo"
              Pronouns.He
              "a stout road-priest"
              "cleric"
              (13, 10, 14, 8, 16, 12)
              [ Insight; Medicine ]
              [ "Mace", Weapon "mace", true
                "Chain Shirt", Armor "chain-shirt", true
                "Shield", Armor "shield", true
                "Holy Symbol", Gear, false ]
          member'
              "Shen"
              Pronouns.He
              "a quiet monk of the river shrine"
              "monk"
              (10, 16, 13, 8, 15, 12)
              [ Acrobatics; Stealth ]
              [ "Quarterstaff", Weapon "quarterstaff", true ]
          member'
              "Tamsin"
              Pronouns.She
              "a sworn paladin of the road"
              "paladin"
              (16, 10, 13, 8, 12, 15)
              [ Athletics; Persuasion ]
              [ "Longsword", Weapon "longsword", true
                "Chain Mail", Armor "chain-mail", true
                "Kite Shield", Armor "shield", true ]
          member'
              "Garrick"
              Pronouns.He
              "a hired sword, a steady fighter"
              "fighter"
              (16, 12, 15, 10, 13, 8)
              [ Athletics; Perception ]
              [ "Battleaxe", Weapon "battleaxe", true; "Scale Mail", Armor "scale-mail", true ] ]
      Weather = "a grey, still morning"
      StartMinutes = 9 * 60
      Brief = None
      Given = []
      Land = None
      Nearby = [] }

/// XP awards until every party member has reached `level` (the level-ups bring the feature pools and spell slots).
[<TailCall>]
let rec private raised (level: int) (world: World) =
    if world.Party |> List.forall (fun id -> world.Characters[id].Level >= level) then
        world
    else
        raised level (Evolve.fold world (Xp.awardXp world High))

let private wounded (who: string) (amount: int) (world: World) =
    Evolve.fold world (Harm.damage world.Characters[CharacterId who] amount Slashing "an earlier fight")

/// The Lantern Road party at level 3 (Korga the barbarian, Lysa the bard, Odo the cleric, Shen the monk, Tamsin the
/// paladin, Garrick the fighter) at a toll bridge, with a Hostile wolf and a toll keeper. Korga, Shen and Garrick are
/// hurt, so the healing features have something to mend.
let private lanternRoad =
    lazy
        (build
            lanternOpening
            [ npc Pronouns.He "Toll Keeper" (Some "commoner") Indifferent
              hostile Pronouns.It "Grey Wolf" "a lean, hungry wolf" "wolf"
              exitTo "The Mill Road" ]
         |> raised 3
         |> wounded "korga" 9
         |> wounded "shen" 6
         |> wounded "garrick" 8)

/// The same road with Korga's Rages spent: the feature is still asked for, and code refuses it.
let private lanternSpent =
    lazy (Evolve.fold lanternRoad.Value [ ResourceSet(CharacterId "korga", Features.Pools.rage, 0) ])

/// The Lantern Road party mid-fight with two wolves (one Close, one Near).
let private lanternFight =
    lazy
        (build
            lanternOpening
            [ hostile Pronouns.It "Grey Wolf" "a lean, hungry wolf" "wolf"
              hostile Pronouns.It "Scarred Wolf" "a wolf with a torn ear" "wolf"
              exitTo "The Mill Road" ]
         |> raised 3
         |> wounded "korga" 9
         |> wounded "shen" 6
         |> wounded "garrick" 8
         |> fighting
             [ partyAt "shen" 19
               partyAt "lysa" 16
               foeAt "grey-wolf" 14 Close
               foeAt "scarred-wolf" 14 Near
               partyAt "korga" 12
               partyAt "tamsin" 10
               partyAt "garrick" 8
               partyAt "odo" 5 ])

/// Six heroes of level 5 with powers to ride on a blow or to use beside one, against the dead and a living robber (#610).
let private cryptFight =
    lazy
        (let ofLantern =
            lanternOpening.Party |> List.filter (fun hero -> List.contains hero.Name [ "Korga"; "Shen"; "Odo" ])

         build
             { lanternOpening with
                 Party =
                     ofLantern
                     @ [ member'
                             "Wick"
                             Pronouns.They
                             "a soft-footed thief"
                             "rogue"
                             (8, 16, 13, 14, 12, 10)
                             [ Stealth; SleightOfHand; Perception; Acrobatics ]
                             [ "Shortbow", Weapon "shortbow", true
                               "Dagger", Weapon "dagger", false
                               "Leather Armor", Armor "leather-armor", true ]
                         member'
                             "Sorrel"
                             Pronouns.She
                             "a tracker of the pine woods"
                             "ranger"
                             (12, 16, 13, 10, 15, 8)
                             [ Survival; Perception; Stealth ]
                             [ "Longbow", Weapon "longbow", true; "Leather Armor", Armor "leather-armor", true ]
                         member'
                             "Vane"
                             Pronouns.He
                             "a scholar with a dark bargain"
                             "warlock"
                             (8, 14, 14, 12, 10, 16)
                             [ Arcana; Deception ]
                             [ "Dagger", Weapon "dagger", true; "Leather Armor", Armor "leather-armor", true ] ] }
             [ hostile Pronouns.It "Shambling Zombie" "a drowned man that walks" "zombie"
               hostile Pronouns.It "Bone Archer" "a skeleton with a bow" "skeleton"
               hostile Pronouns.He "Grave Robber" "a living man with a crowbar" "bandit"
               exitTo "The Mill Road" ]
         |> raised 5
         |> wounded "korga" 9
         |> fighting
             [ partyAt "wick" 19
               partyAt "shen" 17
               partyAt "sorrel" 16
               foeAt "grave-robber" 14 Close
               foeAt "shambling-zombie" 13 Close
               foeAt "bone-archer" 12 Near
               partyAt "korga" 11
               partyAt "vane" 9
               partyAt "odo" 5 ])

// ---------- Worlds for the rulings set (#181; evals/labelled/rulings.json) ----------

/// Compass beach with Mira hurt (4 HP down) and holding one Potion of Healing; Bram, Old Tam and the Wolf here.
let private compassPotion =
    lazy
        (let stocked =
            build
                Samples.compass
                [ npc Pronouns.He "Old Tam" (Some "commoner") Friendly
                  npc Pronouns.It "Wolf" (Some "wolf") Hostile
                  CreateItem
                      { Name = "Potion of Healing"
                        Description = "a small red vial"
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "mira"
                        Quantity = 1 } ]

         Evolve.fold stocked (Harm.damage stocked.Characters[CharacterId "mira"] 4 Piercing "a wolf's bite"))

/// The Lantern Road with Korga and Garrick both down and dying (0 HP, no death saves yet); Odo, a cleric with
/// Medicine, is up.
let private lanternDying =
    lazy
        (let road = lanternRoad.Value

         let down (world: World) (who: string) =
             let character = world.Characters[CharacterId who]
             Evolve.fold world (Harm.damage character character.Hp.Current Slashing "a wolf's bite")

         down (down road "korga") "garrick")

/// The Lantern Road with Shen hurt and Poisoned (a wolf's tainted bite), for Tamsin's Lay on Hands.
let private lanternPoisoned =
    lazy
        (let road = lanternRoad.Value
         Evolve.fold road (Decide.conditionAdded road road.Characters[CharacterId "shen"] Poisoned (Some 60)))

// ---------- The view set (#247; evals/labelled/interpreter-view.json) ----------

/// A page with these events, words and arc events.
let private viewPage (number: int) (events: Event list) (narration: string) (arced: Event list) : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = ""
      Summary = narration
      Narration = narration
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = (if arced.IsEmpty then None else Some arced)
      Interpreted = None
      Cast = None
      Setting = None }

/// A page of these words alone, for a set whose lines answer the page before (#323).
let told (narration: string) = viewPage 0 [] narration []

/// The events these ops make on `world` (every one must be accepted).
let private decided (world: World) (ops: Op list) =
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    match Decide.applyOps context world ops with
    | world', events, [] -> world', events
    | _, _, rejected -> failwithf "view fixture setup rejected: %A" rejected

/// Someone the story arc made (#211), with the plain look #238 gives an arc-made person.
let private arcPerson pronouns name concept statBlock attitude : Op =
    CreateCharacter
        { Name = name
          Pronouns = Some pronouns
          Concept = concept
          Visual = "an ordinary-looking person in everyday clothes"
          Description = ""
          StatBlock = statBlock
          Attitude = attitude
          Place = Place "here"
          Carrying = [] }

/// The compass beach as two pages. Page 0: a hostile bandit in plain sight and a goblin skulker tagged hidden. Page 1:
/// the arc brings in two people at the party's place: Wenna Saltgrave, whom the page's narration names, and Corvin
/// Hale (a smuggler), whom no words name, so the players do not know him (PlayersView).
let private viewShore =
    lazy
        (let setup =
            match Setup.opening Samples.compass with
            | Ok events -> events
            | Error errors -> failwithf "view fixture opening: %A" errors

         let opened = Evolve.fold Evolve.empty setup

         let shore, first =
             decided
                 opened
                 [ npc Pronouns.He "Bandit" (Some "bandit") Hostile
                   npc Pronouns.It "Goblin Skulker" (Some "goblin-warrior") Hostile
                   SetTag(Character(CharacterId "goblin-skulker"), "hidden") ]

         let _, arced =
             decided
                 shore
                 [ arcPerson
                       Pronouns.She
                       "Wenna Saltgrave"
                       "a scarred thug in the smugglers' pay"
                       (Some "bandit")
                       Hostile
                   arcPerson
                       Pronouns.He
                       "Corvin Hale"
                       "a smuggler watching the party for his crew"
                       (Some "bandit")
                       Hostile ]

         [ viewPage 0 (setup @ first) "A bandit blocks the path along the beach, cudgel raised." []
           viewPage 1 [] "Wenna Saltgrave, a scarred thug, steps out from behind the nets with her knife drawn." arced ])

/// The harbour steps as two pages, for the view set's blind confirmation (#247, interpreter-view-blind.json). Page 0:
/// Mara Vale and a Customs Guard, hostile and in plain sight, and Orrin Vale (Mara's brother), hostile and tagged
/// hidden. Page 1: the arc brings in Dagny Holt, whom the narration names, and Pell Ashdown (a cutpurse), whom no words
/// name.
let private viewHarbour =
    lazy
        (let setup =
            match Setup.opening Samples.drownedBell with
            | Ok events -> events
            | Error errors -> failwithf "view fixture opening: %A" errors

         let opened = Evolve.fold Evolve.empty setup

         let steps, first =
             decided
                 opened
                 [ npc Pronouns.She "Mara Vale" (Some "bandit") Hostile
                   npc Pronouns.He "Customs Guard" (Some "guard") Hostile
                   npc Pronouns.He "Orrin Vale" (Some "bandit") Hostile
                   SetTag(Character(CharacterId "orrin-vale"), "hidden") ]

         let _, arced =
             decided
                 steps
                 [ arcPerson
                       Pronouns.She
                       "Dagny Holt"
                       "a dock boss who runs the harbour's smuggling"
                       (Some "bandit")
                       Hostile
                   arcPerson Pronouns.They "Pell Ashdown" "a cutpurse working for Orrin Vale" (Some "bandit") Hostile ]

         [ viewPage 0 (setup @ first) "Mara Vale and a customs guard bar the harbour steps, blades out." []
           viewPage 1 [] "Dagny Holt shoulders through the crowd on the quay, a hook in her fist." arced ])

let private playFolder =
    PlayItems.folder (RepoRoot.find (DirectoryInfo(Directory.GetCurrentDirectory())))

/// The pages behind a fixture: the view set's (#247), so what the arc made and what the pages named count, and a play
/// item's (#229, in `playItems`); none for every other fixture, whose world is all it needs.
let pagesIn (playItems: string) =
    function
    | name when PlayItems.isPlay name -> PlayItems.pages playItems name
    | "view-shore" -> viewShore.Value
    | "view-harbour" -> viewHarbour.Value
    | _ -> []

let pages = pagesIn playFolder

/// The fight fixtures' names (for the set checks).
let fights =
    [ "wolves-fight"; "wolves-down"; "goblins-fight"; "bandits-fight"; "lantern-fight"; "crypt-fight" ]

/// A fixture's world, a play item's being read from `playItems`.
let worldIn (playItems: string) =
    function
    | name when PlayItems.isPlay name -> Evolve.ofPages (PlayItems.pages playItems name)
    | "compass-beach" -> compassBeach.Value
    | "tam-nets" -> tamNets.Value
    | "bell-steps" -> bellSteps.Value
    | "greyhollow-gate" -> greyhollowGate.Value
    | "wolves-fight" -> wolvesFight.Value
    | "wolves-down" -> wolvesDown.Value
    | "goblins-fight" -> goblinsFight.Value
    | "bandits-fight" -> banditsFight.Value
    | "lantern-road" -> lanternRoad.Value
    | "lantern-spent" -> lanternSpent.Value
    | "lantern-fight" -> lanternFight.Value
    | "crypt-fight" -> cryptFight.Value
    | "compass-potion" -> compassPotion.Value
    | "lantern-dying" -> lanternDying.Value
    | "lantern-poisoned" -> lanternPoisoned.Value
    | "view-shore" -> Evolve.ofPages viewShore.Value
    | "view-harbour" -> Evolve.ofPages viewHarbour.Value
    | other -> failwith $"no fixture '{other}'"

let world = worldIn playFolder
