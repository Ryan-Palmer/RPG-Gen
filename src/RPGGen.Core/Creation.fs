/// Character and world creation for the new-story wizard (Phase 2), by the SRD 5.2.1 "Creating a Character": the
/// Standard Array placed by the player, a background's increase (+2 to one ability, +1 to another), the class's
/// skills and expertise, and the class's starting equipment (option A). The page sends choices; this module builds
/// the opening spec from them, so the rules stay in code. Cut for the storybook (docs/rules-cuts.md): species,
/// background skills, tools and feats; item counts (a set such as 4 Handaxes is one item); spells until Phase 5.
module RPGGen.Core.Creation

open FsToolkit.ErrorHandling

/// The SRD's Standard Array.
let standardArray = [ 15; 14; 13; 12; 10; 8 ]

let private scores str dex con int wis cha =
    { Str = str
      Dex = dex
      Con = con
      Int = int
      Wis = wis
      Cha = cha }

/// The SRD's "Standard Array by Class" table: where each class puts the array.
let suggested (classKey: string) : AbilityScores option =
    match classKey with
    | "barbarian" -> Some(scores 15 13 14 10 12 8)
    | "bard" -> Some(scores 8 14 12 13 10 15)
    | "cleric" -> Some(scores 14 8 13 10 15 12)
    | "druid" -> Some(scores 8 12 14 13 15 10)
    | "fighter" -> Some(scores 15 14 13 8 10 12)
    | "monk" -> Some(scores 12 15 13 10 14 8)
    | "paladin" -> Some(scores 15 10 13 8 12 14)
    | "ranger" -> Some(scores 12 15 13 8 14 10)
    | "rogue" -> Some(scores 12 15 13 14 10 8)
    | "sorcerer" -> Some(scores 10 13 14 8 12 15)
    | "warlock" -> Some(scores 8 14 13 12 10 15)
    | "wizard" -> Some(scores 8 12 13 15 14 10)
    | _ -> None

/// Starting equipment, option A, and the gold that comes with it.
type Kit =
    { Gear: Setup.GearSpec list
      GoldGp: int }

let private weapon name key equip : Setup.GearSpec =
    { Name = name
      Kind = Weapon key
      Count = 1
      Equip = equip }

let private armor name key : Setup.GearSpec =
    { Name = name
      Kind = Armor key
      Count = 1
      Equip = true }

let private gear name : Setup.GearSpec =
    { Name = name
      Kind = Gear
      Count = 1
      Equip = false }

/// What is sold in lots comes with its count (#419), or it would be a broken lot and sell for nothing.
let private many count (gear: Setup.GearSpec) = { gear with Count = count }

/// The class's starting equipment (option A in the SRD's class tables). The first weapon, the armour and the shield
/// are equipped; a set (4 Handaxes, 20 Arrows) is one item; "of your choice" items are a sensible pick.
let kit (classKey: string) : Kit option =
    match classKey with
    | "barbarian" ->
        Some
            { Gear = [ weapon "Greataxe" "greataxe" true; weapon "Handaxes" "handaxe" false; gear "Explorer's Pack" ]
              GoldGp = 15 }
    | "bard" ->
        Some
            { Gear =
                [ armor "Leather Armor" "leather-armor"
                  weapon "Daggers" "dagger" true
                  gear "Lute"
                  gear "Entertainer's Pack" ]
              GoldGp = 19 }
    | "cleric" ->
        Some
            { Gear =
                [ armor "Chain Shirt" "chain-shirt"
                  armor "Shield" "shield"
                  weapon "Mace" "mace" true
                  gear "Holy Symbol"
                  gear "Priest's Pack" ]
              GoldGp = 7 }
    | "druid" ->
        Some
            { Gear =
                [ armor "Leather Armor" "leather-armor"
                  armor "Shield" "shield"
                  weapon "Sickle" "sickle" true
                  weapon "Quarterstaff" "quarterstaff" false
                  gear "Explorer's Pack"
                  gear "Herbalism Kit" ]
              GoldGp = 9 }
    | "fighter" ->
        Some
            { Gear =
                [ armor "Chain Mail" "chain-mail"
                  weapon "Greatsword" "greatsword" true
                  weapon "Flail" "flail" false
                  many 8 (weapon "Javelins" "javelin" false)
                  gear "Dungeoneer's Pack" ]
              GoldGp = 4 }
    | "monk" ->
        Some
            { Gear =
                [ weapon "Spear" "spear" true
                  weapon "Daggers" "dagger" false
                  gear "Flute"
                  gear "Explorer's Pack" ]
              GoldGp = 11 }
    | "paladin" ->
        Some
            { Gear =
                [ armor "Chain Mail" "chain-mail"
                  armor "Shield" "shield"
                  weapon "Longsword" "longsword" true
                  many 6 (weapon "Javelins" "javelin" false)
                  gear "Holy Symbol"
                  gear "Priest's Pack" ]
              GoldGp = 9 }
    | "ranger" ->
        Some
            { Gear =
                [ armor "Studded Leather Armor" "studded-leather-armor"
                  weapon "Scimitar" "scimitar" true
                  weapon "Shortsword" "shortsword" false
                  weapon "Longbow" "longbow" false
                  many 20 (gear "Arrows")
                  gear "Quiver"
                  gear "Sprig of Mistletoe"
                  gear "Explorer's Pack" ]
              GoldGp = 7 }
    | "rogue" ->
        Some
            { Gear =
                [ armor "Leather Armor" "leather-armor"
                  weapon "Shortsword" "shortsword" true
                  weapon "Daggers" "dagger" false
                  weapon "Shortbow" "shortbow" false
                  many 20 (gear "Arrows")
                  gear "Quiver"
                  gear "Thieves' Tools"
                  gear "Burglar's Pack" ]
              GoldGp = 8 }
    | "sorcerer" ->
        Some
            { Gear =
                [ weapon "Spear" "spear" true
                  weapon "Daggers" "dagger" false
                  gear "Crystal"
                  gear "Dungeoneer's Pack" ]
              GoldGp = 28 }
    | "warlock" ->
        Some
            { Gear =
                [ armor "Leather Armor" "leather-armor"
                  weapon "Sickle" "sickle" true
                  weapon "Daggers" "dagger" false
                  gear "Orb"
                  gear "Book of Occult Lore"
                  gear "Scholar's Pack" ]
              GoldGp = 15 }
    | "wizard" ->
        Some
            { Gear =
                [ weapon "Quarterstaff" "quarterstaff" true
                  weapon "Daggers" "dagger" false
                  gear "Robe"
                  gear "Spellbook"
                  gear "Scholar's Pack" ]
              GoldGp = 5 }
    | _ -> None

/// Skills with Expertise at level 1: the Rogue chooses two (the Bard gains it at level 2).
let expertiseCount (classKey: string) = if classKey = "rogue" then 2 else 0

/// One character as the wizard's page sends it.
type PcChoice =
    {
        Name: string
        /// The player's choice (#311); None is refused.
        Pronouns: Pronouns option
        Concept: string
        Looks: string // the frozen visual description (pictures)
        Class: string // SRD class key
        /// The Standard Array placed on the six abilities, before the background increase.
        Array: AbilityScores
        Plus2: Ability
        Plus1: Ability
        Skills: Skill list
        Expertise: Skill list
    }

/// The new story as the wizard's page sends it.
type WorldChoice =
    { Title: string
      Genre: string
      Tone: string
      Magic: string
      Limits: string
      ArtStyle: string
      Place: string
      PlaceDescription: string
      PlaceLooks: string
      Weather: string
      StartHour: int
      Party: PcChoice list }

/// Free text goes into every prompt: names stay short and descriptions stay a sentence or two.
let maxTitle = 60
let maxName = 40
let maxLine = 300
let maxParty = 4

let private values (abilities: AbilityScores) =
    [ abilities.Str; abilities.Dex; abilities.Con; abilities.Int; abilities.Wis; abilities.Cha ]

/// The scores with `amount` added to one ability.
let increase (ability: Ability) (amount: int) (abilities: AbilityScores) =
    match ability with
    | Strength ->
        { abilities with
            Str = abilities.Str + amount }
    | Dexterity ->
        { abilities with
            Dex = abilities.Dex + amount }
    | Constitution ->
        { abilities with
            Con = abilities.Con + amount }
    | Intelligence ->
        { abilities with
            Int = abilities.Int + amount }
    | Wisdom ->
        { abilities with
            Wis = abilities.Wis + amount }
    | Charisma ->
        { abilities with
            Cha = abilities.Cha + amount }

let private require (rules: (bool * string) list) : Validation<unit, string> =
    match rules |> List.filter (fst >> not) |> List.map snd with
    | [] -> Ok()
    | errors -> Error errors

let private text (label: string) (limit: int) (value: string) =
    [ value.Trim() <> "", $"{label} is empty"
      value.Length <= limit, $"{label} is longer than {limit} characters" ]

let private optionalText (label: string) (limit: int) (value: string) =
    [ value.Length <= limit, $"{label} is longer than {limit} characters" ]

/// A name becomes an id (Slug.ofName): it needs a letter or digit a-z / 0-9, and "here" is the party's place in ops.
/// A blank name is already reported by `text`.
let private nameRules (label: string) (value: string) =
    let slug = Slug.ofName value

    [ value.Trim() = "" || slug <> "", $"{label} needs at least one plain letter or digit (a-z, 0-9)"
      slug <> "here", $"{label} cannot be \"Here\"" ]

/// One character's sheet spec from the page's choices: the array check, the increase, the class kit and gold.
/// Skills are checked against the class by Setup.newPc (through `opening`).
let pc (choice: PcChoice) : Validation<Setup.PcSpec, string> =
    result {
        let label = if choice.Name.Trim() = "" then "a character" else choice.Name.Trim()

        let! classKit =
            kit choice.Class
            |> Result.requireSome
                [ $"""{label}: unknown class '{choice.Class}'; use one of {Srd.classes
                                                                           |> List.filter (fun data -> (kit data.Key).IsSome)
                                                                           |> List.map _.Key
                                                                           |> String.concat ", "}""" ]

        do!
            require (
                text "a character's name" maxName choice.Name
                @ nameRules $"{label}'s name" choice.Name
                @ optionalText $"{label}'s concept" maxLine choice.Concept
                @ text $"{label}'s looks" maxLine choice.Looks
                @ [ choice.Pronouns.IsSome, $"{label}: choose their pronouns"
                    List.sort (values choice.Array) = List.sort standardArray,
                    $"""{label}: the scores must be the Standard Array ({standardArray |> List.map string |> String.concat ", "}), each used once"""
                    choice.Plus2 <> choice.Plus1, $"{label}: the +2 and the +1 go to different abilities"
                    choice.Expertise.Length = expertiseCount choice.Class,
                    $"{label}: a level-1 {choice.Class} has {expertiseCount choice.Class} Expertise skills" ]
            )

        return
            { Name = choice.Name.Trim()
              Pronouns = choice.Pronouns
              // An empty concept would leave "Name: ;" in every prompt: the class stands in for it.
              Concept = if choice.Concept.Trim() = "" then $"an adventuring {choice.Class}" else choice.Concept.Trim()
              Visual = choice.Looks.Trim()
              Description = ""
              Class = choice.Class
              Abilities = choice.Array |> increase choice.Plus2 2 |> increase choice.Plus1 1
              Skills = choice.Skills
              Expertise = choice.Expertise
              Gear = classKit.Gear
              GoldGp = classKit.GoldGp }
    }

/// The opening spec from the wizard's choices, checked as far as the opening page itself (Setup.opening).
let opening (choice: WorldChoice) : Validation<Setup.OpeningSpec, string> =
    validation {
        // and!: the world's errors and every character's errors are reported together.
        let! () =
            require (
                text "the title" maxTitle choice.Title
                @ text "the genre" maxLine choice.Genre
                @ optionalText "the tone" maxLine choice.Tone
                @ optionalText "the magic" maxLine choice.Magic
                @ optionalText "the limits" maxLine choice.Limits
                @ text "the art style" maxLine choice.ArtStyle
                @ text "the starting place's name" maxName choice.Place
                @ nameRules "the starting place's name" choice.Place
                @ text "the starting place's description" maxLine choice.PlaceDescription
                @ text "the starting place's looks" maxLine choice.PlaceLooks
                @ optionalText "the weather" maxLine choice.Weather
                @ [ choice.StartHour >= 0 && choice.StartHour <= 23, "the starting hour is 0 to 23"
                    not choice.Party.IsEmpty && choice.Party.Length <= maxParty,
                    $"the party is 1 to {maxParty} characters"
                    // Distinct as ids: "Wren" and "Wren." would both answer to "Wren" in the text.
                    (choice.Party |> List.map (fun pc -> Slug.ofName pc.Name) |> List.distinct |> List.length) =
                        choice.Party.Length,
                    "two characters share a name" ]
            )

        and! party = choice.Party |> List.traverseValidationA pc

        let spec: Setup.OpeningSpec =
            { Bible =
                { Title = choice.Title.Trim()
                  Genre = choice.Genre.Trim()
                  Tone = choice.Tone.Trim()
                  Magic = choice.Magic.Trim()
                  Limits = choice.Limits.Trim()
                  ArtStyle = choice.ArtStyle.Trim() }
              StartName = choice.Place.Trim()
              StartDescription = choice.PlaceDescription.Trim()
              StartVisual = choice.PlaceLooks.Trim()
              Party = party
              Weather = if choice.Weather.Trim() = "" then "fair weather" else choice.Weather.Trim()
              StartMinutes = choice.StartHour * 60
              Brief = None
              Given = [] }

        let! _ = Setup.opening spec
        return spec
    }
