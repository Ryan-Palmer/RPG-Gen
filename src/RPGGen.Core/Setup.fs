/// Story setup: player-character sheets (SRD level 1) and the opening page's events.
module RPGGen.Core.Setup

open FsToolkit.ErrorHandling

type GearSpec =
    { Name: string
      Kind: ItemKind
      Equip: bool }

type PcSpec =
    { Name: string
      Concept: string
      Visual: string
      Description: string
      Class: string // SRD class key
      Abilities: AbilityScores
      Skills: Skill list // from the class's choices
      Expertise: Skill list // rogues and bards gain this at level 1 / 2
      Gear: GearSpec list
      GoldGp: int }

type OpeningSpec =
    { Bible: WorldBible
      StartName: string
      StartDescription: string
      StartVisual: string
      Party: PcSpec list
      Weather: string
      StartMinutes: int } // time of day on day 1, e.g. 17 * 60 + 40

let private require (rules: (bool * string) list) : Validation<unit, string> =
    match rules |> List.filter (fst >> not) |> List.map snd with
    | [] -> Ok()
    | errors -> Error errors

/// A level-1 PC: HP = hit die maximum + Con modifier (SRD), saves and skills from the class.
let newPc (w: World) (spec: PcSpec) (location: LocationId) : Validation<Event list, string> =
    validation {
        let! cls =
            match Srd.tryClass spec.Class with
            | Some c -> Ok c
            | None -> Error [ $"""unknown class '{spec.Class}'; use one of {Srd.classes |> List.map _.Key |> String.concat ", "}""" ]

        do!
            require
                [ spec.Skills.Length = cls.SkillCount, $"{cls.Name} chooses {cls.SkillCount} skills"
                  spec.Skills |> List.forall (fun s -> cls.SkillChoices |> List.contains s),
                  $"{spec.Name}: a skill is not on the {cls.Name} list"
                  spec.Expertise |> List.forall (fun s -> spec.Skills |> List.contains s),
                  "expertise needs proficiency in the skill"
                  [ spec.Abilities.Str; spec.Abilities.Dex; spec.Abilities.Con; spec.Abilities.Int; spec.Abilities.Wis; spec.Abilities.Cha ]
                  |> List.forall (fun s -> s >= 3 && s <= 20),
                  "ability scores are 3 to 20" ]

        let id = CharacterId(Slug.unique (World.idTaken w) (Slug.ofName spec.Name))
        let con = Rules.modifier spec.Abilities.Con
        let hp = max 1 (cls.HitDie + con)

        let c =
            { Id = id
              Name = spec.Name
              Kind = PlayerCharacter
              Concept = spec.Concept
              Visual = spec.Visual
              Description = spec.Description
              Class = Some cls.Key
              Level = 1
              Xp = 0
              Abilities = spec.Abilities
              SkillProficiencies = Set.ofList spec.Skills
              Expertise = Set.ofList spec.Expertise
              SaveProficiencies = Set.ofList cls.Saves
              Hp = { Current = hp; Max = hp; Temp = 0 }
              HitDie = cls.HitDie
              HitDice = { Current = 1; Max = 1; Recharge = OnLongRest }
              Attacks = []
              ArmorClass = 10 + Rules.modifier spec.Abilities.Dex
              Conditions = Map.empty
              Exhaustion = 0
              Life = Alive
              Attitude = Friendly
              Location = location
              Resources = Map.empty
              Equipped = Set.empty
              Gold = spec.GoldGp * 100
              Tags = Set.empty }

        let w1 = Evolve.evolve w (CharacterCreated c)

        let items, _ =
            spec.Gear
            |> List.mapFold
                (fun (w: World) g ->
                    let item =
                        { Id = ItemId(Slug.unique (World.idTaken w) (Slug.ofName $"{spec.Name} {g.Name}"))
                          Name = g.Name
                          Kind = g.Kind
                          Description = ""
                          Holder = HeldBy id
                          Quantity = 1
                          Tags = Set.empty }

                    (item, g.Equip), Evolve.evolve w (ItemCreated item))
                w1

        let events =
            [ CharacterCreated c
              for item, equip in items do
                  ItemCreated item
                  if equip then Equipped(id, item.Id) ]

        let after = Evolve.fold w events
        let ac = Sheet.armorClass after after.Characters[id]
        return if ac <> c.ArmorClass then events @ [ ArmorClassSet(id, ac) ] else events
    }

/// Page 0: the world bible, the first place, the party, the clock and the weather.
let opening (spec: OpeningSpec) : Validation<Event list, string> =
    validation {
        do! require [ not spec.Party.IsEmpty, "the party needs at least one character" ]
        let start = LocationId(Slug.ofName spec.StartName)

        let first =
            [ StoryBegan(spec.Bible, start)
              LocationCreated
                  { Id = start
                    Name = spec.StartName
                    Description = spec.StartDescription
                    Visual = spec.StartVisual
                    Exits = []
                    Tags = Set.empty }
              TimeAdvanced spec.StartMinutes
              WeatherSet spec.Weather ]

        let! _, events =
            spec.Party
            |> List.fold
                (fun acc pc ->
                    validation {
                        let! w, events = acc
                        let! evs = newPc w pc start
                        return Evolve.fold w evs, events @ evs
                    })
                (Ok(Evolve.fold Evolve.empty first, first))

        return events
    }
