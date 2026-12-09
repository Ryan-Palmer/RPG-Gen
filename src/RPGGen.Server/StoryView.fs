/// What the storybook page shows besides the pages themselves: the party's sheets and packs, quests, places,
/// the journal and each page's dice, computed from the world fold. Flat records of plain values (strings for
/// statuses), so the page never decodes Core unions, and only what the players may see: no DM notebook,
/// no hidden exits, no destroyed items.
module RPGGen.Server.StoryView

open System
open RPGGen.Core
open RPGGen.Engine

type AbilityView =
    { Key: string // "STR"
      Name: string // "Strength"
      Score: int
      Modifier: int
      Save: bool } // proficient in its saving throw

type SkillView =
    { Name: string // "Sleight of Hand"
      Bonus: int
      Expertise: bool }

type ItemView =
    { Id: string
      Name: string
      /// weapon | armor | shield | gear | treasure
      Category: string
      Quantity: int
      Equipped: bool
      Description: string
      ValueCp: int option // treasure only
      Inside: string option } // the container's name, for things packed inside another item

type MemberView =
    { Id: string
      Name: string
      Concept: string
      Description: string
      Visual: string
      ClassName: string option // "Rogue"
      Level: int
      Xp: int
      Hp: int
      HpMax: int
      HpTemp: int
      ArmorClass: int
      Proficiency: int
      Abilities: AbilityView list
      Skills: SkillView list
      Conditions: string list // "Poisoned"
      Exhaustion: int
      /// alive | down | dead
      Life: string
      Gold: int // copper pieces
      Items: ItemView list
      /// The character's portrait, relative to the story folder, once it has been drawn (Phase 3).
      Portrait: string option }

type QuestView =
    { Id: string
      Title: string
      Goal: string
      /// active | completed | failed
      Status: string
      Outcome: string option
      Notes: string list }

type ExitView = { Label: string; To: string; ToName: string }

type PlaceView =
    { Id: string
      Name: string
      Description: string
      Here: bool
      Visited: bool
      Exits: ExitView list }

type JournalEntry =
    { Number: int
      Input: string
      Summary: string }

/// One roll, ready for the dice badge.
type RollView =
    { Who: string
      /// "Stealth check", "Dexterity saving throw", "attacks the wolf with Shortsword", "against Bram"
      What: string
      Faces: int list // one die, or two with advantage or disadvantage
      Kept: int
      Modifier: int
      Total: int
      /// "DC 15", "AC 13", "vs 12"; "" when nothing was rolled
      Against: string
      /// success | failure | hit | critical | miss | win | loss | refused
      Outcome: string
      Damage: int option
      Reason: string option } // why a refused action could not be done

type PageDice = { Number: int; Rolls: RollView list }

type StoryView =
    { Header: StoryHeader
      Pages: Page list
      Sheet: string // the Phase 1 text page's sheet (the state slice as text)
      Party: MemberView list
      Quests: QuestView list
      Places: PlaceView list
      Journal: JournalEntry list
      Dice: PageDice list
      Names: Map<string, string> // every character id -> name
      Clock: string // "Day 1, evening"
      Weather: string
      /// The non-player characters met, as the party saw them (the Bestiary ribbon; Bestiary.people).
      People: Bestiary.PersonView list }

/// "SleightOfHand" -> "Sleight of Hand"
let words (caseName: string) =
    let spaced =
        caseName
        |> Seq.mapi (fun index letter -> if index > 0 && Char.IsUpper letter then $" {letter}" else string letter)
        |> String.concat ""

    spaced.Replace(" Of ", " of ")

let private abilityKeys =
    [ Strength, "STR"
      Dexterity, "DEX"
      Constitution, "CON"
      Intelligence, "INT"
      Wisdom, "WIS"
      Charisma, "CHA" ]

let private alive (item: Item) = not (item.Tags.Contains "destroyed")

let private category (item: Item) =
    match item with
    | Sheet.ShieldItem _ -> "shield"
    | _ ->
        match item.Kind with
        | Weapon _ -> "weapon"
        | Armor _ -> "armor"
        | Gear -> "gear"
        | Treasure _ -> "treasure"

let private itemView (owner: Character) (inside: string option) (item: Item) =
    { Id = Id.item item.Id
      Name = item.Name
      Category = category item
      Quantity = item.Quantity
      Equipped = owner.Equipped.Contains item.Id
      Description = item.Description
      ValueCp =
        match item.Kind with
        | Treasure value -> Some value
        | _ -> None
      Inside = inside }

/// The live items inside a container, and inside those, each with the name of the container it is in.
let rec private packed (world: World) (owner: Character) (container: Item) : ItemView list =
    world.Items.Values
    |> Seq.filter (fun item -> item.Holder = InContainer container.Id && alive item)
    |> Seq.toList
    |> List.collect (fun item -> itemView owner (Some container.Name) item :: packed world owner item)

/// Everything a character carries: equipped first, then the rest by name, then what is packed inside.
let private carried (world: World) (character: Character) =
    let held =
        World.itemsHeldBy character.Id world
        |> List.filter alive
        |> List.sortBy (fun item -> not (character.Equipped.Contains item.Id), item.Name)

    (held |> List.map (itemView character None)) @ (held |> List.collect (packed world character))

let private life =
    function
    | Alive -> "alive"
    | Down -> "down"
    | Dead -> "dead"

let memberView (portraitOf: CharacterId -> string option) (world: World) (character: Character) : MemberView =
    { Id = Id.character character.Id
      Name = character.Name
      Concept = character.Concept
      Description = character.Description
      Visual = character.Visual
      ClassName = character.Class |> Option.bind Srd.tryClass |> Option.map _.Name
      Level = character.Level
      Xp = character.Xp
      Hp = character.Hp.Current
      HpMax = character.Hp.Max
      HpTemp = character.Hp.Temp
      ArmorClass = character.ArmorClass
      Proficiency = Sheet.proficiency character
      Abilities =
        abilityKeys
        |> List.map (fun (ability, key) ->
            { Key = key
              Name = string ability
              Score = Sheet.score character.Abilities ability
              Modifier = Sheet.modifier character ability
              Save = character.SaveProficiencies.Contains ability })
      Skills =
        character.SkillProficiencies
        |> Seq.map (fun skill ->
            { Name = words (string skill)
              Bonus = Sheet.skillBonus character skill
              Expertise = character.Expertise.Contains skill })
        |> Seq.toList
      Conditions = character.Conditions |> Map.keys |> Seq.map (string >> words) |> Seq.toList
      Exhaustion = character.Exhaustion
      Life = life character.Life
      Gold = character.Gold
      Items = carried world character
      Portrait = portraitOf character.Id }

let questView (quest: Quest) : QuestView =
    let status, outcome =
        match quest.Status with
        | Active -> "active", None
        | Completed outcome -> "completed", Some outcome
        | Failed outcome -> "failed", Some outcome

    { Id = Id.quest quest.Id
      Title = quest.Title
      Goal = quest.Goal
      Status = status
      Outcome = outcome
      Notes = quest.Notes }

let placeView (world: World) (location: Location) : PlaceView =
    let nameOf id =
        world.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)

    { Id = Id.location location.Id
      Name = location.Name
      Description = location.Description
      Here = location.Id = world.PartyLocation
      Visited = location.Id = world.PartyLocation || location.Tags.Contains "visited"
      Exits =
        location.Exits
        |> List.filter (fun exit -> not (exit.Tags.Contains "hidden"))
        |> List.map (fun exit ->
            { Label = exit.Label
              To = Id.location exit.To
              ToName = nameOf exit.To }) }

let private checkName =
    function
    | SkillCheck skill -> $"{words (string skill)} check"
    | AbilityCheck ability -> $"{ability} check"
    | SavingThrow ability -> $"{ability} saving throw"

/// One page's rolls for the dice badge; actions that needed no roll are left out.
let rollViews (world: World) (rolls: RollResult list) : RollView list =
    let name id =
        world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    let rolled who what (roll: D20) against outcome damage =
        { Who = name who
          What = what
          Faces = roll.Faces
          Kept = roll.Kept
          Modifier = roll.Modifier
          Total = roll.Total
          Against = against
          Outcome = outcome
          Damage = damage
          Reason = None }

    rolls
    |> List.collect (fun result ->
        match result with
        | Checked(who, check, dc, roll, success) ->
            [ rolled who (checkName check) roll $"DC {dc}" (if success then "success" else "failure") None ]
        | Contested(who, roll, opponent, opposing, actorWins) ->
            [ rolled who $"against {name opponent}" roll $"vs {opposing.Total}" (if actorWins then "win" else "loss") None ]
        | Attacked(attacker, target, weapon, roll, targetAc, hit, critical, damage) ->
            let outcome =
                if critical then "critical"
                elif hit then "hit"
                else "miss"

            [ rolled attacker $"attacks {name target} with {weapon}" roll $"AC {targetAc}" outcome (if hit then Some damage else None) ]
        | Refused(who, reason) ->
            [ { Who = name who
                What = "cannot"
                Faces = []
                Kept = 0
                Modifier = 0
                Total = 0
                Against = ""
                Outcome = "refused"
                Damage = None
                Reason = Some reason } ]
        | Unrolled _ -> [])

/// "Day 2, early morning"
let clock (GameTime minutes) =
    let day = minutes / 1440 + 1
    let hour = (minutes % 1440) / 60

    let part =
        if hour < 5 then "deep night"
        elif hour < 8 then "early morning"
        elif hour < 12 then "morning"
        elif hour < 14 then "midday"
        elif hour < 17 then "afternoon"
        elif hour < 20 then "evening"
        else "night"

    $"Day {day}, {part}"

/// A page as the players may see it: without its committed events, which carry the DM's notebook and hidden
/// exits (everything the page needs from them is in the view's other fields).
let forPlayers (page: Page) : Page = { page with Events = [] }

/// The story as the book shows it; `portraitOf` says where a character's drawn portrait is (None: not drawn).
let ofStoryWith (portraitOf: CharacterId -> string option) (story: Store.Story) : StoryView =
    let world = story.World

    { Header = story.Header
      Pages = story.Pages |> List.map forPlayers
      Sheet = Prompts.stateSlice world []
      Party = world.Party |> List.choose (fun id -> World.tryCharacter id world) |> List.map (memberView portraitOf world)
      Quests =
        world.Quests.Values
        |> Seq.map questView
        |> Seq.sortBy (fun quest -> quest.Status <> "active")
        |> Seq.toList
      Places =
        world.Locations.Values
        |> Seq.map (placeView world)
        |> Seq.sortBy (fun place -> not place.Here, place.Name)
        |> Seq.toList
      Journal =
        story.Pages
        |> List.map (fun page ->
            { Number = page.Number
              Input = page.Input
              Summary = page.Summary })
      Dice =
        story.Pages
        |> List.map (fun page ->
            { Number = page.Number
              Rolls = rollViews world page.Rolls })
      Names = world.Characters |> Seq.map (fun pair -> Id.character pair.Key, pair.Value.Name) |> Map.ofSeq
      Clock = clock world.Clock
      Weather = world.Weather
      People = Bestiary.people portraitOf story.Pages }

/// The story with no portraits (tests, and stories never illustrated).
let ofStory (story: Store.Story) = ofStoryWith (fun _ -> None) story

// ---------- The new-story wizard's class data ----------

type SkillChoice = { Key: Skill; Name: string }

/// What the wizard's page needs to offer a class (the rules stay in Core.Creation; the page only offers them).
type ClassView =
    { Key: string
      Name: string
      HitDie: int
      Saves: string list
      SkillCount: int
      Skills: SkillChoice list
      Expertise: int
      /// The SRD's suggested placement of the Standard Array.
      Suggested: AbilityScores
      Kit: string list
      GoldGp: int }

/// An ability as the wizard offers it: `Field` is its name in AbilityScores (the placed array).
type AbilityChoice = { Key: Ability; Name: string; Field: string }

/// Everything the wizard's page offers, from Core: the page holds no rules of its own.
type CreationView =
    { Classes: ClassView list
      Abilities: AbilityChoice list
      StandardArray: int list
      /// The art style a new world starts with (Illustrate's default engraving).
      ArtStyle: string
      MaxParty: int
      MaxTitle: int
      MaxName: int
      MaxLine: int }

/// The twelve SRD classes the wizard offers.
let classes: ClassView list =
    Srd.classes
    |> List.choose (fun data ->
        match Creation.suggested data.Key, Creation.kit data.Key with
        | Some suggested, Some kit ->
            Some
                { Key = data.Key
                  Name = data.Name
                  HitDie = data.HitDie
                  Saves = data.Saves |> List.map string
                  SkillCount = data.SkillCount
                  Skills = data.SkillChoices |> List.map (fun skill -> { Key = skill; Name = words (string skill) })
                  Expertise = Creation.expertiseCount data.Key
                  Suggested = suggested
                  Kit = kit.Gear |> List.map _.Name
                  GoldGp = kit.GoldGp }
        | _ -> None)

/// The wizard's offer.
let creation: CreationView =
    { Classes = classes
      Abilities =
        [ Strength, "Str"; Dexterity, "Dex"; Constitution, "Con"; Intelligence, "Int"; Wisdom, "Wis"; Charisma, "Cha" ]
        |> List.map (fun (ability, field) -> { Key = ability; Name = string ability; Field = field })
      StandardArray = Creation.standardArray
      ArtStyle = Illustrate.engraving
      MaxParty = Creation.maxParty
      MaxTitle = Creation.maxTitle
      MaxName = Creation.maxName
      MaxLine = Creation.maxLine }
