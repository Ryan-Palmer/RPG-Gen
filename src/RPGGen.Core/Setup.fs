/// Story setup: player-character sheets (SRD level 1) and the opening page's events.
module RPGGen.Core.Setup

open FsToolkit.ErrorHandling

type GearSpec =
    {
        Name: string
        Kind: ItemKind
        /// How many pieces: 4 handaxes, 20 arrows.
        Count: int
        Equip: bool
    }

type PcSpec =
    { Name: string
      Pronouns: Pronouns option // None only for a companion from a log before #311
      Concept: string
      Visual: string
      Description: string
      Class: string // SRD class key
      Abilities: AbilityScores
      Skills: Skill list // from the class's choices
      Expertise: Skill list // rogues and bards gain this at level 1 / 2
      Gear: GearSpec list
      GoldGp: int }

/// A place that the start's description tells of, a few steps away (#484): in the world from page 1.
type NearbyPlace =
    { Name: string
      Description: string
      Visual: string
      WayThere: string // from the start
      WayBack: string }

/// A place of a known land, as the player's region file has it.
type KnownPlace =
    { Name: string
      Safe: bool
      Hub: bool
      Kind: PlaceKind }

/// The land of a known world that a story begins in, from the player's own region file (#516, docs/design/known-lands.md).
type KnownLand =
    {
        Name: string
        World: string
        Places: KnownPlace list
        Residents: Resident list
        /// The library's cards of those of the residents who are from it (#640).
        Cards: GivenPerson list
    }

type OpeningSpec =
    { Bible: WorldBible
      StartName: string
      StartDescription: string
      StartVisual: string
      Nearby: NearbyPlace list // made before the arc is written, so its cast can name them
      Party: PcSpec list
      Weather: string
      StartMinutes: int // time of day on day 1, e.g. 17 * 60 + 40
      Brief: QuestBrief option // from the quest builder (#222); None: no event for it
      Given: GivenPerson list // from the character library (#331); none: no event for it
      Land: KnownLand option } // from a region file (#516); None: no event for it

/// A level-1 PC with the id `id`: HP = hit die maximum + Con modifier (SRD), saves and skills from the class.
let pcAs (id: CharacterId) (world: World) (spec: PcSpec) (location: LocationId) : Validation<Event list, string> =
    result {
        let! classData =
            Srd.tryClass spec.Class
            |> Result.requireSome
                [ $"""unknown class '{spec.Class}'; use one of {Srd.classes |> List.map _.Key |> String.concat ", "}""" ]

        // Worn armour by slot (SRD: one suit of armour and one shield at a time; Decide's Equip replaces).
        let worn slot =
            spec.Gear
            |> List.filter (fun gear ->
                gear.Equip
                && (match gear.Kind with
                    | Armor key -> Srd.tryArmor key |> Option.exists (fun armor -> slot armor.Category)
                    | _ -> false))
            |> List.length

        do!
            Lookup.require
                [ spec.Skills.Length = classData.SkillCount, $"{classData.Name} chooses {classData.SkillCount} skills"
                  worn (fun category -> category <> Srd.ArmorCategory.Shield) <= 1,
                  $"{spec.Name}: only one body armour can be worn"
                  worn (fun category -> category = Srd.ArmorCategory.Shield) <= 1,
                  $"{spec.Name}: only one shield can be held at a time"
                  spec.Skills |> List.forall (fun skill -> classData.SkillChoices |> List.contains skill),
                  $"{spec.Name}: a skill is not on the {classData.Name} list"
                  spec.Expertise |> List.forall (fun skill -> spec.Skills |> List.contains skill),
                  "expertise needs proficiency in the skill"
                  List.distinct spec.Skills = spec.Skills, $"{spec.Name}: a skill is chosen twice"
                  List.distinct spec.Expertise = spec.Expertise, $"{spec.Name}: an expertise is chosen twice"
                  [ spec.Abilities.Str
                    spec.Abilities.Dex
                    spec.Abilities.Con
                    spec.Abilities.Int
                    spec.Abilities.Wis
                    spec.Abilities.Cha ]
                  |> List.forall (fun score -> score >= 3 && score <= 20),
                  "ability scores are 3 to 20" ]

        let constitution = Rules.modifier spec.Abilities.Con
        let hp = max 1 (classData.HitDie + constitution)

        let character =
            { Id = id
              Name = spec.Name
              Kind = PlayerCharacter
              Concept = spec.Concept
              Visual = spec.Visual
              Description = spec.Description
              Class = Some classData.Key
              Level = 1
              Xp = 0
              Abilities = spec.Abilities
              SkillProficiencies = Set.ofList spec.Skills
              Expertise = Set.ofList spec.Expertise
              SaveProficiencies = Set.ofList classData.Saves
              Hp = { Current = hp; Max = hp; Temp = 0 }
              HitDie = classData.HitDie
              HitDice =
                { Current = 1
                  Max = 1
                  Recharge = OnLongRest }
              Attacks = []
              StatBlock = None
              ArmorClass = 10 + Rules.modifier spec.Abilities.Dex
              Conditions = Map.empty
              Exhaustion = 0
              Life = Alive
              Attitude = Friendly
              Location = location
              // Spell slots and the spells code prepares (#24), and class feature uses (#27); empty and None for a class
              // with none.
              Resources =
                Map.fold
                    (fun pools name pool -> Map.add name pool pools)
                    (Spellcasting.pools classData.Key 1)
                    (ClassFeatures.pools classData.Key 1 spec.Abilities)
              Equipped = Set.empty
              Purse = spec.GoldGp
              Tags = Set.empty
              Spells = Spellcasting.prepared classData.Key 1
              Concentration = None
              Active = None
              DeathSaves = None
              Joined = None
              Brought = None
              Pronouns = spec.Pronouns
              FightsWith = None
              Improved = None }

        let withCharacter = Evolve.evolve world (CharacterCreated character)

        let items, _ =
            spec.Gear
            |> List.mapFold
                (fun (worldSoFar: World) gear ->
                    let item =
                        { Id = ItemId(Slug.unique (World.idTaken worldSoFar) (Slug.ofName $"{spec.Name} {gear.Name}"))
                          Name = gear.Name
                          Kind = gear.Kind
                          Description = ""
                          Holder = HeldBy id
                          Quantity = gear.Count
                          Tags = Set.empty }

                    (item, gear.Equip), Evolve.evolve worldSoFar (ItemCreated item))
                withCharacter

        let events =
            [ CharacterCreated character
              for item, equip in items do
                  ItemCreated item

                  if equip then
                      Equipped(id, item.Id) ]

        let after = Evolve.fold world events
        let ac = Sheet.armorClass after after.Characters[id]
        return if ac <> character.ArmorClass then events @ [ ArmorClassSet(id, ac) ] else events
    }

/// A level-1 PC with a new id from their name (`pcAs`).
let newPc (world: World) (spec: PcSpec) (location: LocationId) : Validation<Event list, string> =
    pcAs (CharacterId(Slug.unique (World.idTaken world) (Slug.ofName spec.Name))) world spec location

/// The places of an opening, the first and those near by, each with an id that is not `taken`; the first one's id too.
let places (taken: string -> bool) (spec: OpeningSpec) : LocationId * Event list =
    // Through the same cut as every other id (#86): a long name is cut to the id limit, and a name with no
    // ASCII letters or digits ("北の森") gives no slug, so the place is "start". Ids valid before are unchanged.
    let start =
        match Slug.ofName spec.StartName with
        | "" -> LocationId "start"
        | slug -> LocationId(Slug.unique taken slug)

    let nearby =
        spec.Nearby
        |> List.mapFold
            (fun held place ->
                let id =
                    LocationId(Slug.unique (fun slug -> taken slug || Set.contains slug held) (Slug.ofName place.Name))

                (id, place), held.Add(Id.location id))
            (Set.singleton (Id.location start))
        |> fst

    let place id name description visual =
        LocationCreated
            { Id = id
              Name = name
              Description = description
              Visual = visual
              Exits = []
              Tags = Set.empty }

    let way from toward label =
        ExitAdded(
            from,
            { To = toward
              Label = label
              Tags = Set.empty }
        )

    start,
    [ place start spec.StartName spec.StartDescription spec.StartVisual
      for id, near in nearby do
          place id near.Name near.Description near.Visual
          way start id near.WayThere
          way id start near.WayBack ]

/// What the region file says of the places made, so that the model is not asked; its map; and who lives there.
let ofLand (places: (LocationId * string) list) (weather: string) (land: KnownLand) : Event list =
    let known =
        places
        |> List.choose (fun (id, name) ->
            land.Places
            |> List.tryFind (fun place -> Slug.samePlace place.Name name)
            |> Option.map (fun place -> id, place))

    [ for id, place in known do
          PlaceJudged(id, place.Safe)
          HubJudged(id, place.Hub)
          KindJudged(id, place.Kind)
      RegionOpened
          { Name = land.Name
            Places = places |> List.map fst |> Set.ofList
            World = Some land.World
            Weather = Some weather }
      if not land.Residents.IsEmpty then
          ResidentsKnown land.Residents
      if not land.Cards.IsEmpty then
          PeopleKept land.Cards ]

/// Page 0: the world bible, the first place, the party, the clock and the weather.
let opening (spec: OpeningSpec) : Validation<Event list, string> =
    validation {
        let start, places = places (fun _ -> false) spec

        let first =
            [ StoryBegan(spec.Bible, start)
              yield! places
              TimeAdvanced spec.StartMinutes
              WeatherSet spec.Weather
              yield! spec.Brief |> Option.map BriefGiven |> Option.toList
              if not spec.Given.IsEmpty then
                  PeopleGiven spec.Given
              yield!
                  spec.Land
                  |> Option.map (
                      ofLand
                          (places
                           |> List.choose (function
                               | LocationCreated place -> Some(place.Id, place.Name)
                               | _ -> None))
                          spec.Weather
                  )
                  |> Option.defaultValue [] ]

        let startWorld = Evolve.fold Evolve.empty first

        // Every character is checked against the start world, applicatively, so one bad character does not hide the
        // rest (and the empty-party error comes with them). Ids depend on earlier characters, so the build follows.
        let! () = Lookup.require [ not spec.Party.IsEmpty, "the party needs at least one character" ]
        and! _ = spec.Party |> List.traverseValidationA (fun pc -> newPc startWorld pc start)

        let! _, events =
            spec.Party
            |> List.fold
                (fun soFar pc ->
                    result {
                        let! world, events = soFar
                        let! created = newPc world pc start
                        return Evolve.fold world created, events @ created
                    })
                (Ok(Evolve.fold Evolve.empty first, first))

        return events
    }
