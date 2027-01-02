/// What the storybook page shows besides the pages themselves: the party's sheets and packs, quests, places,
/// the journal and each page's dice, computed from the world fold. Flat records of plain values (strings for
/// statuses), so the page never decodes Core unions, and only what the players may see: no DM notebook,
/// no hidden exits, no destroyed items.
module RPGGen.Server.StoryView

open System
open System.Security.Cryptography
open System.Text
open System.Text.Json.Serialization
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
    {
        Id: string
        Name: string
        /// weapon | armor | shield | gear | treasure
        Category: string
        Quantity: int
        Equipped: bool
        Description: string
        /// What its card tells (#648): what it is, its numbers, and what is in it.
        About: string
        Facts: string list
        Holds: string list
        /// Its picture under /items (#649).
        Picture: string option
        Worth: int option // treasure only: the whole stack, in gold
        Inside: string option
    } // the container's name, for things packed inside another item

type AnimalView = { Kind: string; Attack: string }

type MemberView =
    {
        Id: string
        Name: string
        Concept: string
        Description: string
        Visual: string
        /// "they/them" (#311); None in a story older than that.
        Pronouns: string option
        ClassName: string option // "Rogue"
        /// An animal companion's stat block and its attack (#319): "mastiff", "Bite +3, 1d6+1 piercing".
        Animal: AnimalView option
        Level: int
        Xp: int
        Hp: int
        HpMax: int
        HpTemp: int
        ArmorClass: int
        Proficiency: int
        Abilities: AbilityView list
        Skills: SkillView list
        /// Spells, slots, features and uses left, in plain words (#595).
        Powers: Powers.Sheet
        Conditions: string list // "Poisoned"
        /// A line for each spell at work that they cast or that is on them (Ask.spellsOn).
        Spells: string list
        Exhaustion: int
        /// alive | down | dead
        Life: string
        /// When a companion joined the party ("Day 2, evening", #224); None for the story's own characters.
        Joined: string option
        Purse: int // in gold
        Items: ItemView list
        /// The character's portrait, relative to the story folder, once it has been drawn (Phase 3): the newest drawn
        /// look's (#44).
        Portrait: string option
        /// Their earlier looks' portraits that were drawn, oldest first (#44).
        EarlierPortraits: string list
    }

type QuestView =
    {
        Id: string
        Title: string
        Goal: string
        /// active | completed | failed
        Status: string
        Outcome: string option
        Notes: string list
    }

type ExitView =
    {
        Label: string
        To: string
        ToName: string
        /// What is seen there while nobody gets through (#567). None: open.
        Shut: string option
    }

/// A place as the sheets below tell it; the page has the map (`MapView`) instead.
type PlaceView =
    { Id: string
      Name: string
      Description: string
      Here: bool
      Visited: bool
      Exits: ExitView list }

/// A spot on one of the map's sheets, numbered from 1.
type SpotView = { Sheet: int; X: float; Y: float }

/// A place on the book's map (#340; Chart.Place).
type MapPlace =
    {
        Id: string
        Name: string
        State: string // "visited", "sight" or "heard"
        Kind: string option // "building", "under" and so on; None draws the plain mark
        Here: bool
        At: SpotView option
        Description: string // "" until visited
        Ways: ExitView list // none until visited
        Pages: int list
        /// Whether the party may set out for it now (Travel.maySetOut).
        SetOut: bool
        /// So near that the player may say that they are there already (Chart.Place).
        Near: bool
        /// How far it is from the party (Chart.Place).
        FarOff: string option
        /// Something may stop the party on the way (Chart.Place).
        MayBeStopped: bool
    }

type RoadView =
    {
        From: string
        To: string
        Bend: float
        /// Nobody gets through it now (#567).
        Shut: bool
    }

/// A region's name on one of its sheets (#365).
type RegionView = { Sheet: int; Name: string }

/// A road from a place to another region (#365).
type LeavingView = { From: string; Region: string }

/// The book's map (Chart.ofPages): only what is uncovered, and no word or number of the rest.
type MapView =
    { Places: MapPlace list
      Roads: RoadView list
      Party: SpotView option
      Regions: RegionView list
      Leaving: LeavingView list }

/// A question asked at the table and the DM's answer (#120), as the Journal shows it.
type AsideView = { Question: string; Answer: string }

/// A deal made at a trader's counter (#328), in the ledger's words.
type DealView = { Trader: string; Line: string }

/// Where the party was going when the road stopped it (#348): the button under the page goes on.
type GoingView = { Id: string; Name: string }

/// The gold that a robber asks the party for (#531): the page's button pays it.
type DemandView = { By: string; Sum: string }

/// A chronicle entry (#29) as the Journal shows it: what happened on pages From to Through.
type ChronicleView =
    { From: int
      Through: int
      Text: string }

type JournalEntry =
    {
        Number: int
        /// What the player wrote, a command in words (Commands.inWords): the page's heading.
        Input: string
        Summary: string
        /// The questions asked at the table while this was the latest page (#120), oldest first.
        Asides: AsideView list
        /// The deals made at traders' counters on it (#328), oldest first.
        Deals: DealView list
        /// A line for each hero who gained a level on it (#595).
        Gained: string list
        /// A line for each boon of a minute cast on it, and each spell that ended (Powers.lasting).
        Lasts: string list
        /// The chronicle entry written after this page (#29), if one was.
        Chronicle: ChronicleView option
    }

/// One roll, ready for the dice badge.
type RollView =
    {
        Who: string
        /// "Stealth check", "Dexterity saving throw", "attacks the wolf with Shortsword", "against Bram"
        What: string
        Faces: int list // one die, or two with advantage or disadvantage; with "healed", each healing die
        /// The healing dice's sides; only with "healed", when the log has them. Without it, `Faces` are d20s.
        Sides: int option
        Kept: int
        Modifier: int
        Total: int
        /// "DC 15", "AC 13", "vs 12"; "" when nothing was rolled
        Against: string
        /// success | failure | hit | critical | miss | win | loss | refused | healed; on round pages also initiative | skipped | closed
        Outcome: string
        Damage: int option
        /// The damage dice, each size in turn, when the log has them. Their sum may differ from `Damage` (resistance).
        DamageDice: RolledDice list option
        /// Hit points that came back; only with the outcome "healed".
        Regained: int option
        Reason: string option // why a refused or skipped turn could not be taken, or what a closed one was spent on
        /// How the numbers were worked out, for the badge's card (#666).
        Working: Workings.WorkingView option
        // Round pages only (#102); None elsewhere, so other pages' JSON is unchanged.
        /// party | foe: the side of whoever rolled.
        Side: string option
        /// Whose turn the roll belongs to (a character id; their name is `Who`). None for initiative, which comes
        /// before the turns. The page groups a round's rolls by it, in initiative order.
        Turn: string option
        /// The fight's round.
        Round: int option
    }

/// One combatant in a round page's order of battle, as the players see them: a word for their health, never numbers.
type CombatantView =
    {
        Id: string
        Name: string
        /// party | foe
        Side: string
        /// unhurt | hurt | bloodied (half or less) | down | dead, as the page ends
        Health: string
        /// A foe's distance from the party as the page ends (#198): close | a move away | far off. None for party
        /// members, the dead, and fights saved before zones.
        Zone: string option
        /// What code had a party member do who was given no order this round (#301): "pressed the attack" or "kept on
        /// guard". None for one given an order, and for one who lost the turn and so did neither.
        Defaulted: string option
    }

type PageDice =
    {
        Number: int
        Rolls: RollView list
        /// The fight's round on this page; None outside a fight.
        Round: int option
        /// The order of battle on a round page (initiative order, highest first); None outside a fight.
        Order: CombatantView list option
    }

/// A story's header as the players see it: no RNG seed (with it the dice could be foretold).
type HeaderView =
    {
        Id: string
        Title: string
        Created: DateTimeOffset
        /// Set on a fork: the story it was taken from and the page.
        Parent: ParentLink option
        /// The cover drawn for the library (#38), relative to the story folder; None until drawn.
        Cover: string option
        /// The art style preset its pictures are drawn in (#10, a `CreationView.Styles` key); None: the world's own.
        Style: string option
        /// The difficulty chosen in the wizard (#154); None: none chosen, played as Hard.
        Difficulty: StoryDifficulty option
        /// Set on a sequel (#223): the book it goes on from, and which book this is.
        Follows: FollowsLink option
        /// The book has closed and someone in the party is alive: the next book may begin (#223, Sequel.mayFollow).
        MayFollow: bool
    }

type StoryView =
    {
        Header: HeaderView
        Pages: Page list
        /// The sheet the suggester and the asker read (Suggest.prompt, Questions.prompt). It still describes the places in
        /// sight, which the page must not, so it is never sent.
        [<JsonIgnore>]
        TableSheet: string
        Party: MemberView list
        Quests: QuestView list
        Map: MapView
        /// Where the stopped journey was going, while the party may go on (#348).
        Going: GoingView option
        /// While robbers wait for their gold (#531).
        Demand: DemandView option
        Journal: JournalEntry list
        /// The story's chapters, decided by code from the log (#39; Chapters.ofPages).
        Chapters: Chapters.ChapterView list
        /// The "Previously..." recap for a reopened story (#49; Recap.ofPages); None when there is nothing to recall.
        Recap: Recap.RecapView option
        /// Every player character is dead (#126): the tale ends here. The page closes the book under the last page and
        /// offers tear-out and fork in place of the quill; the server refuses new turns.
        Ended: bool
        /// A fight goes on.
        Fighting: bool
        /// The last page's picture has still to be drawn (#363; `Pictures.plateToCome`, set by the server). Any other plate
        /// without a picture stays without, unless the reader asks for it (`Draws`).
        PlateToCome: bool
        /// The last page's own steps still go on (`Pictures.isUnfinished`, set by the server): a page that no longer hears
        /// its turn's stream looks again for what they find.
        Unfinished: bool
        /// What is missing from the story because a file of it was damaged (#599), in words for the reader (set by the server).
        Missing: string list
        /// Pictures are on (set by the server): a page that missed its picture can still have it drawn (#594).
        Draws: bool
        Dice: PageDice list
        /// Each page's music mood, in page order (#47; MusicMoods.ofPages).
        Moods: string list
        Names: Map<string, string> // character id -> name, for the party and the people met (#91)
        Clock: string // "Day 1, evening"
        Weather: string
        /// The non-player characters met, as the party saw them (the Bestiary ribbon; Bestiary.people).
        People: Bestiary.PersonView list
    }

let private abilityKeys =
    [ Strength, "STR"
      Dexterity, "DEX"
      Constitution, "CON"
      Intelligence, "INT"
      Wisdom, "WIS"
      Charisma, "CHA" ]

let private alive (item: Item) = not (item.Tags.Contains "destroyed")

let category (item: Item) =
    match item with
    | Sheet.ShieldItem _ -> "shield"
    | _ ->
        match item.Kind with
        | Weapon _ -> "weapon"
        | Armor _ -> "armor"
        | Gear -> "gear"
        | Treasure _ -> "treasure"

let private itemView (world: World) (owner: Character) (inside: string option) (item: Item) =
    { Id = Id.item item.Id
      Name = item.Name
      Category = category item
      Quantity = item.Quantity
      Equipped = owner.Equipped.Contains item.Id
      Description =
        match item.Description, Packs.told world item with
        | "", (_ :: _ as things) -> $"""holds {String.concat ", " things}"""
        // Its own words first: `playersSheet` reads from "holds " on.
        | description, (_ :: _ as things) -> $"""{description}; holds {String.concat ", " things}"""
        | description, [] -> description
      About = ItemFacts.about item
      Facts = ItemFacts.facts world owner item
      Holds = Packs.told world item
      Picture = ItemPicture.file item
      Worth =
        match item.Kind with
        | Treasure worth -> Some worth
        | _ -> None
      Inside = inside }

/// The live items inside a container, and inside those, each with the name of the container it is in.
let rec private packed (world: World) (owner: Character) (container: Item) : ItemView list =
    world.Items.Values
    |> Seq.filter (fun item -> item.Holder = InContainer container.Id && alive item)
    |> Seq.toList
    |> List.collect (fun item -> itemView world owner (Some container.Name) item :: packed world owner item)

/// Everything a character carries: equipped first, then the rest by name, then what is packed inside.
let private carried (world: World) (character: Character) =
    let held =
        World.itemsHeldBy character.Id world
        |> List.filter alive
        |> List.sortBy (fun item -> not (character.Equipped.Contains item.Id), item.Name)

    (held |> List.map (itemView world character None)) @ (held |> List.collect (packed world character))

let private life =
    function
    | Alive -> "alive"
    | Down -> "down"
    | Dead -> "dead"

/// "Day 2, early morning"
let clock (time: GameTime) =
    let part =
        match World.dayPart time with
        | DayPart.DeepNight -> "deep night"
        | DayPart.EarlyMorning -> "early morning"
        | DayPart.Morning -> "morning"
        | DayPart.Midday -> "midday"
        | DayPart.Afternoon -> "afternoon"
        | DayPart.Evening -> "evening"
        | DayPart.Night -> "night"

    $"Day {World.minutes time / 1440 + 1}, {part}"

let private animalView (world: World) (character: Character) : AnimalView option =
    if not (World.isAnimal character) then
        None
    else
        let attack = Sheet.attackWith world character None
        let bonus = if attack.ToHit >= 0 then $"+{attack.ToHit}" else string attack.ToHit

        character.StatBlock
        |> Option.bind Srd.tryStatBlock
        |> Option.map (fun block ->
            { Kind = block.Name.ToLowerInvariant()
              Attack =
                $"{attack.Name} {bonus}, {Dice.format attack.Damage} {(string attack.DamageType).ToLowerInvariant()}" })

/// `portraitsOf` gives a character's drawn portraits, oldest first: the last is the one shown.
let memberView (portraitsOf: CharacterId -> string list) (world: World) (character: Character) : MemberView =
    let drawn = portraitsOf character.Id

    { Id = Id.character character.Id
      Name = character.Name
      // Of a companion whom no page has told of, the card says already that they joined.
      Concept = if character.Concept = PlayersView.joined then "" else character.Concept
      Description = character.Description
      Visual = character.Visual
      Pronouns = character.Pronouns |> Option.map Pronouns.written
      ClassName = character.Class |> Option.bind Srd.tryClass |> Option.map _.Name
      Animal = animalView world character
      Level = character.Level
      Xp = character.Xp
      Hp = character.Hp.Current
      HpMax = character.Hp.Max
      HpTemp = character.Hp.Temp
      ArmorClass = Checks.armorClass world character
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
            { Name = Commands.skillName skill
              Bonus = Sheet.skillBonus character skill
              Expertise = character.Expertise.Contains skill })
        |> Seq.toList
      Powers = Powers.sheet character
      Conditions = character.Conditions |> Map.keys |> Seq.map (string >> Text.spaced) |> Seq.toList
      Spells =
        Ask.spellsOn world
        |> List.filter (fun spell -> spell.Caster = character.Id || List.contains character.Id spell.On)
        |> List.map _.Line
      Exhaustion = character.Exhaustion
      Life = life character.Life
      Joined = character.Joined |> Option.map clock
      Purse = character.Purse
      Items = carried world character
      Portrait = List.tryLast drawn
      EarlierPortraits = drawn |> List.truncate (max 0 (drawn.Length - 1)) }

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

/// What is seen at the shut way between two places (#567).
let private shutAs (world: World) (one: LocationId) (other: LocationId) =
    world.Shut |> List.tryFind (fun way -> way.Has one && way.Has other) |> Option.map _.Seen

/// A place as the players see it; `visited` is every place the party has stood (Evolve.visited).
let placeView (world: World) (visited: Set<LocationId>) (location: Location) : PlaceView =
    let nameOf id = world.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)

    { Id = Id.location location.Id
      Name = location.Name
      Description = location.Description
      Here = location.Id = world.PartyLocation
      Visited = visited.Contains location.Id
      Exits =
        location.Exits
        |> List.filter (fun exit -> not (exit.Tags.Contains "hidden"))
        |> List.map (fun exit ->
            { Label = exit.Label
              To = Id.location exit.To
              ToName = nameOf exit.To
              Shut = shutAs world location.Id exit.To }) }

let private mapView (pages: Page list) (world: World) : MapView =
    let chart = Chart.ofPages pages world

    let spotView (number, spot: Layout.Spot) =
        { Sheet = number
          X = spot.X
          Y = spot.Y }

    { Places =
        [ for place in chart.Places do
              { Id = Id.location place.Id
                Name = place.Name
                State =
                  match place.State with
                  | Chart.Visited -> "visited"
                  | Chart.InSight -> "sight"
                  | Chart.HeardOf -> "heard"
                Kind = place.Kind |> Option.map (fun kind -> (string kind).ToLowerInvariant())
                Here = place.Here
                At = place.Spot |> Option.map spotView
                Description = place.Description
                Ways =
                  [ for way in place.Ways do
                        { Label = way.Label
                          To = Id.location way.To
                          ToName = world.Locations[way.To].Name
                          Shut = shutAs world place.Id way.To } ]
                Pages = place.Pages
                SetOut = place.MaySetOut
                Near = place.IsNear
                FarOff = place.FarOff
                MayBeStopped = place.MayBeStopped } ]
      Roads =
        [ for (one, other), bend in chart.Roads do
              { From = Id.location one
                To = Id.location other
                Bend = bend
                Shut =
                  (shutAs world one other).IsSome
                  // Only once they have stood at one end and seen it.
                  && chart.Places
                     |> List.exists (fun place -> place.State.IsVisited && (place.Id = one || place.Id = other)) } ]
      Party = chart.Party |> Option.map spotView
      Regions =
        [ for KeyValue(sheet, name) in chart.Regions do
              { Sheet = sheet; Name = name } ]
      Leaving =
        [ for from, region in chart.Leaving do
              { From = Id.location from
                Region = region } ] }

let private checkName =
    function
    | SkillCheck skill -> $"{Commands.skillName skill} check"
    | AbilityCheck ability -> $"{ability} check"
    | SavingThrow ability -> $"{ability} saving throw"

/// Who rolled: the first named for a shared initiative roll; None for a turn with no roll.
let private rollerOf =
    function
    | Checked(who, _, _, _, _)
    | Contested(who, _, _, _, _)
    | Attacked(who, _, _, _, _, _, _, _)
    | Refused(who, _)
    | DeathSave(who, _, _)
    | Skipped(who, _)
    | Unrolled who
    | Closed(who, _, _) -> Some who
    | Initiative(who, _, _) -> List.tryHead who
    | Helped _ -> None

/// Whose turn each roll belongs to: the roller's, except a saving throw, which is no turn of the saver's (Core's
/// `checkPage`) but part of the turn it was forced in; None for initiative, which comes before the turns. A save against the ward
/// of Sanctuary is the saver's own turn: their attack, or its loss, comes next. `isWarding`: the spell was at work on this page.
let private turnsOf (isWarding: bool) (rolls: RollResult list) =
    let isOwn index who =
        match rolls |> List.tryItem (index + 1) with
        | Some(Attacked(next, _, _, _, _, _, _, _) | Skipped(next, _)) -> isWarding && next = who
        | _ -> false

    rolls
    |> List.indexed
    |> List.mapFold
        (fun previous (index, roll) ->
            match roll with
            | Initiative _ -> None, None
            | Checked(who, SavingThrow Wisdom, _, _, _) when isOwn index who -> Some who, Some who
            | Checked(_, SavingThrow _, _, _, _) -> previous, previous
            | other -> rollerOf other, rollerOf other)
        None
    |> fst

/// Why each attack with two dice was rolled so: the attacker's first reason (`TwoDice`) for their first such roll, and so on.
let private whyTwo (events: Event list) (rolls: RollResult list) =
    let reasons =
        events
        |> List.choose (function
            | TwoDice(who, why) -> Some(who, why)
            | _ -> None)
        |> List.groupBy fst
        |> List.map (fun (who, reasons) -> who, List.map snd reasons)
        |> Map.ofList

    rolls
    |> List.mapFold
        (fun (left: Map<CharacterId, string list>) roll ->
            match roll with
            | Attacked(who, _, _, roll, _, _, _, _) when roll.Advantage <> Normal ->
                match left.TryFind who with
                | Some(why :: rest) ->
                    let which = if roll.Advantage = Advantage then "higher" else "lower"
                    Some $"The {which} of two dice: {why}", left.Add(who, rest)
                | _ -> None, left
            | _ -> None, left)
        reasons
    |> fst

let private sideWord =
    function
    | PartySide -> "party"
    | FoeSide -> "foe"

/// A round page's rolls (`round` Some) carry the roller's side, whose turn it is and the round; `sideOf` says which
/// side someone fights on. Elsewhere those stay None. `isWarding`: as in `turnsOf`. `sure`: what somebody's spell struck with no roll (`sureHits`). `events`: the page's.
let private rollViewsIn
    isWarding
    (world: World)
    (round: int option)
    (sideOf: CharacterId -> Side option)
    (sure: CharacterId -> (string * CharacterId * int) list)
    (context: Workings.Context)
    (rolls: RollResult list)
    : RollView list =
    let events = context.Events
    let name id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    let rolled (who: string) what (roll: D20) against outcome damage =
        { Who = Strangers.heading who
          What = what
          Faces = roll.Faces
          Sides = None
          Kept = roll.Kept
          Modifier = roll.Modifier
          Total = roll.Total
          Against = against
          Outcome = outcome
          Damage = damage
          DamageDice = None
          Regained = None
          Reason = None
          Working = None
          Side = None
          Turn = None
          Round = None }

    // A turn with no dice: why it could not be done, or what it was spent on.
    let unrolled who what outcome reason =
        { rolled
              who
              what
              { Faces = []
                Kept = 0
                Modifier = 0
                Total = 0
                Advantage = Normal }
              ""
              outcome
              None with
            Reason = Some reason }

    let onRound (result: RollResult) (turn: CharacterId option) (view: RollView) =
        match round with
        | None -> view
        | Some _ ->
            { view with
                Side = rollerOf result |> Option.bind sideOf |> Option.map sideWord
                Turn = turn |> Option.map Id.character
                Round = round }

    // The dice of each attack that hit, in the order the log has them, and of each dart spell.
    let blows, darts =
        events
        |> List.fold
            (fun (blows: Map<CharacterId * CharacterId, RolledDice list list>, darts: Map<_, RolledDice list>) event ->
                match event with
                | DamageRolled(OfAttack(roller, target), dice) ->
                    let earlier = blows.TryFind((roller, target)) |> Option.defaultValue []
                    blows.Add((roller, target), earlier @ [ dice ]), darts
                | DamageRolled(OfSpellOnHit(roller, target), dice) ->
                    match blows.TryFind((roller, target)) |> Option.map List.rev with
                    | Some(last :: earlier) -> blows.Add((roller, target), List.rev ((last @ dice) :: earlier)), darts
                    | _ -> blows, darts
                | DamageRolled(OfDarts(roller, target), dice) ->
                    let earlier = darts.TryFind((roller, target)) |> Option.defaultValue []
                    blows, darts.Add((roller, target), earlier @ dice)
                | _ -> blows, darts)
            (Map.empty, Map.empty)

    let blowDice =
        rolls
        |> List.mapFold
            (fun (left: Map<CharacterId * CharacterId, RolledDice list list>) roll ->
                match roll with
                | Attacked(attacker, target, _, _, _, true, _, _) ->
                    match left.TryFind((attacker, target)) with
                    | Some(first :: rest) -> Some first, left.Add((attacker, target), rest)
                    | _ -> None, left
                | _ -> None, left)
            blows
        |> fst

    // Whether each roll is the page's first hit on its target.
    let firstHits =
        rolls
        |> List.mapFold
            (fun (struck: Set<CharacterId>) roll ->
                match roll with
                | Attacked(_, target, _, _, _, true, _, _) -> not (struck.Contains target), struck.Add target
                | _ -> false, struck)
            Set.empty
        |> fst

    List.zip3 rolls (turnsOf isWarding rolls) (List.zip3 (whyTwo events rolls) blowDice firstHits)
    |> List.collect (fun (result, turn, (why, dice, isFirst)) ->
        match result with
        | Checked(who, check, dc, roll, success) ->
            [ { rolled (name who) (checkName check) roll $"DC {dc}" (if success then "success" else "failure") None with
                  Working = Workings.check context who check dc roll success } ]
        | Contested(who, roll, opponent, opposing, actorWins) ->
            [ { rolled
                    (name who)
                    $"against {name opponent}"
                    roll
                    $"vs {opposing.Total}"
                    (if actorWins then "win" else "loss")
                    None with
                  Working = Workings.contest context who opponent roll opposing } ]
        | Attacked(attacker, target, weapon, roll, targetAc, hit, critical, damage) ->
            let outcome =
                if critical then "critical"
                elif hit then "hit"
                else "miss"

            [ { rolled
                    (name attacker)
                    $"attacks {name target} with {weapon}"
                    roll
                    $"AC {targetAc}"
                    outcome
                    (if hit then Some damage else None) with
                  Reason = why
                  // A blow with no die shows its total only.
                  DamageDice = dice |> Option.filter (List.exists (fun group -> not group.Faces.IsEmpty))
                  Working = Workings.attack context attacker target weapon roll hit critical damage dice isFirst } ]
        | Refused(who, reason) -> [ unrolled (name who) "cannot" "refused" reason ]
        | Unrolled who ->
            sure who
            |> List.map (fun (spell, target, amount) ->
                { unrolled (name who) $"strikes {name target} with {spell}" "hit" "no roll needed" with
                    Damage = Some amount
                    DamageDice = darts.TryFind((who, target))
                    Working = darts.TryFind((who, target)) |> Option.bind (Workings.harm spell) })
        | Helped _ -> []
        | Initiative(who, roll, _) ->
            [ { rolled (String.Join(", ", who |> List.map name)) "initiative" roll "" "initiative" None with
                  Working = who |> List.tryHead |> Option.bind (fun first -> Workings.initiative context first roll) } ]
        | DeathSave(who, roll, _) ->
            [ { rolled
                    (name who)
                    "death saving throw"
                    roll
                    "DC 10"
                    (if DeathSaves.succeeds roll.Kept roll.Total then "success" else "failure")
                    None with
                  Working = Workings.deathSave context who roll } ]
        | Skipped(who, reason) ->
            // The last foe fell before their blow: they lose nothing by it.
            let what = if reason = "no foe left standing" then "holds back" else "loses the turn"
            [ unrolled (name who) what "skipped" reason ]
        | Closed(who, toward, _) ->
            [ unrolled (name who) $"closes on {name toward}" "closed" "the turn spent closing the distance" ]
        |> List.map (onRound result turn))

/// One page's rolls for the dice badge, off a round page; actions that needed no roll are left out.
let rollViews (world: World) (rolls: RollResult list) : RollView list =
    let context: Workings.Context =
        { Before = world
          After = world
          Events = []
          Actions = [] }

    rollViewsIn false world None (fun _ -> None) (fun _ -> []) context rolls

/// Whom the caster's spells that never miss struck on this page, and for how much: such a spell has neither an attack nor a saving
/// throw, so its damage stood nowhere in the dice (Magic Missile).
let private sureHits (before: World) (page: Page) (caster: CharacterId) : (string * CharacterId * int) list =
    let reasons =
        page.Actions
        |> List.choose (fun action ->
            match action.Kind with
            | Cast(spell, _) when action.Actor = caster ->
                Spells.tryFind (Id.spell spell)
                |> Option.filter _.Effect.IsAutoHit
                |> Option.bind (fun spell ->
                    before.Characters.TryFind caster
                    |> Option.map (fun character -> $"{character.Name}'s {spell.Name}", spell.Name))
            | _ -> None)
        |> Map.ofList

    page.Events
    |> List.choose (function
        | Damaged(target, amount, _, reason, _) when amount > 0 ->
            reasons.TryFind reason |> Option.map (fun spell -> (spell, target), amount)
        | _ -> None)
    |> List.groupBy fst
    |> List.map (fun ((spell, target), hits) -> spell, target, hits |> List.sumBy snd)

/// The page's rolls with one `Unrolled` for each caster of a spell that never misses, whose line tells of it: a caster who did
/// two things without dice has two, and one whose target then rolls to hold on to a spell of their own has none.
let private withSureCasts (before: World) (page: Page) (rolls: RollResult list) =
    page.Actions
    |> List.map _.Actor
    |> List.distinct
    |> List.filter (sureHits before page >> List.isEmpty >> not)
    |> List.fold
        (fun rolls caster ->
            let others = rolls |> List.filter ((<>) (Unrolled caster))
            let struck = sureHits before page caster |> List.map (fun (_, target, _) -> target)

            let at =
                rolls
                |> List.takeWhile ((<>) (Unrolled caster))
                |> fun earlier ->
                    if earlier.Length < rolls.Length then
                        earlier.Length
                    else
                        others
                        |> List.tryFindIndex (function
                            | Checked(who, SavingThrow _, _, _, _) -> List.contains who struck
                            | _ -> false)
                        |> Option.defaultValue others.Length

            List.insertAt at (Unrolled caster) others)
        rolls

/// The page's rolls as the players see them (`Refusals.told`), with names for ids.
let private toldRolls (rename: string -> string) (before: World) (page: Page) =
    page.Rolls
    |> Refusals.told before page.Input page.Actions
    |> List.map (function
        | Refused(who, reason) -> Refused(who, rename reason)
        | Skipped(who, reason) -> Skipped(who, rename reason)
        | roll -> roll)
    |> withSureCasts before page

/// The page's dice with a line for each blow that tried a caster's hold on a spell (`ConcentrationTried`), after the roll that hurt
/// them: the first such roll for the first try, and so on.
let private withHolds sideOf (world: World) (context: Workings.Context) (page: Page) (views: RollView list) =
    let name id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    let hurts who (view: RollView) =
        view.Damage.IsSome && view.What.Contains $" {name who} with "
        || view.Who = name who && view.What.EndsWith "saving throw"

    page.Events
    |> List.choose (function
        | ConcentrationTried(who, spell, dc, roll, held) -> Some(who, spell, dc, roll, held)
        | _ -> None)
    |> List.groupBy (fun (who, _, _, _, _) -> who)
    |> List.collect (fun (_, tries) -> tries |> List.indexed)
    |> List.fold
        (fun (views: RollView list) (number, (who, spell, dc, roll: D20, held)) ->
            let places = views |> List.indexed |> List.filter (snd >> hurts who) |> List.map fst

            let at = places |> List.tryItem number |> Option.orElse (List.tryLast places)
            let near = at |> Option.map (fun index -> views[index])
            let spell = Spells.tryFind spell |> Option.map _.Name |> Option.defaultValue spell

            let line =
                { Who = name who
                  What = $"keeps {spell} in mind"
                  Faces = roll.Faces
                  Sides = None
                  Kept = roll.Kept
                  Modifier = roll.Modifier
                  Total = roll.Total
                  Against = $"DC {dc}"
                  Outcome = (if held then "success" else "failure")
                  Damage = None
                  DamageDice = None
                  Regained = None
                  Reason = None
                  Working = Workings.check context who (SavingThrow Constitution) dc roll held
                  Side = sideOf who |> Option.map sideWord
                  Turn = near |> Option.bind _.Turn
                  Round = page.Round }

            // After the lines of earlier tries that stand there.
            let after =
                match at with
                | None -> views.Length
                | Some at ->
                    let earlier =
                        views
                        |> List.skip (at + 1)
                        |> List.takeWhile (fun view -> view.Who = line.Who && view.What = line.What)

                    at + 1 + earlier.Length

            views |> List.insertAt after line)
        views

/// The page's dice with a line for each damage roll that no attack roll stands for: one shared by all who save against
/// it, before their saves, and a hazard's or a fall's.
let private withHarm sideOf (world: World) (page: Page) (views: RollView list) =
    let name id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    // A hazard or a fall tells what it did as well: its `Damaged` is the last one of theirs before its dice.
    page.Events
    |> List.mapFold
        (fun (dealt: Map<CharacterId, int>) event ->
            match event with
            | Damaged(who, amount, _, _, _) -> None, dealt.Add(who, amount)
            | DamageRolled(OfArea(roller, spell), dice) -> Some(roller, spell, dice, None), dealt
            | DamageRolled(OfHazard who, dice) -> Some(who, "is hurt", dice, dealt.TryFind who), dealt
            | _ -> None, dealt)
        Map.empty
    |> fst
    |> List.choose id
    |> List.fold
        (fun (views: RollView list) (who, what, dice, damage) ->
            let line =
                { Who = Strangers.heading (name who)
                  What = what
                  Faces = []
                  Sides = None
                  Kept = 0
                  Modifier = 0
                  Total = 0
                  Against = ""
                  Outcome = "harm"
                  Damage = damage
                  DamageDice = Some dice
                  Regained = None
                  Reason = None
                  Working = Workings.harm (if what = "is hurt" then "Harm" else what) dice
                  Side = page.Round |> Option.bind (fun _ -> sideOf who) |> Option.map sideWord
                  Turn = page.Round |> Option.map (fun _ -> Id.character who)
                  Round = page.Round }

            // Before the saves against it: in a round, at the head of its roller's turn.
            let isPlace (view: RollView) =
                match page.Round with
                | Some _ -> view.Turn = line.Turn
                | None -> what <> "is hurt" && view.What.EndsWith "saving throw"

            let at = views |> List.tryFindIndex isPlace |> Option.defaultValue views.Length
            views |> List.insertAt at line)
        views

/// unhurt | hurt | bloodied | down | dead: how someone looks, never their numbers.
let healthWord (character: Character) =
    match character.Life with
    | Dead -> "dead"
    | Down -> "down"
    | Alive when character.Hp.Current >= character.Hp.Max -> "unhurt"
    | Alive when character.Hp.Current * 2 > character.Hp.Max -> "hurt"
    | Alive -> "bloodied"

/// What a member with no order did on a round page (#301): the order code gave them (the page's Actions), if their
/// dice say it was played.
let private byCode (page: Page) (who: CharacterId) =
    let attacked =
        page.Rolls
        |> List.exists (function
            | Attacked(attacker, _, _, _, _, _, _, _) -> attacker = who
            | Closed(mover, _, _) -> mover = who
            | _ -> false)

    let lostTurn =
        page.Rolls
        |> List.exists (function
            | Skipped(one, _)
            | Refused(one, _)
            | DeathSave(one, _, _) -> one = who
            | _ -> false)

    // An attack cantrip that code repeats (#423) may leave only the target's saving throw.
    let saved targets =
        page.Rolls
        |> List.exists (function
            | Checked(target, SavingThrow _, _, _, _) -> List.contains target targets
            | _ -> false)

    page.Actions
    |> List.tryPick (fun order ->
        match order.Kind with
        | Attack _ when order.Actor = who && attacked -> Some "pressed the attack"
        | Cast(_, targets) when order.Actor = who && (attacked || (saved targets && not lostTurn)) ->
            Some "pressed the attack"
        | Dodge _ when order.Actor = who && List.contains (Unrolled who) page.Rolls -> Some "kept on guard"
        | _ -> None)

/// The page's dice with a line for each hit point that came back: healing always works, so no roll tells of it. On a round page
/// it stands with its healer's turn. A long rest heals everybody, and the page says that it was one.
let private withHealing
    sideOf
    (turnOrder: CharacterId list)
    (world: World)
    (context: Workings.Context)
    (page: Page)
    (views: RollView list)
    =
    let name id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    let healerOf patient =
        page.Actions
        |> List.tryFind (fun action ->
            match action.Kind with
            | Cast(spell, targets) ->
                (Spells.tryFind (Id.spell spell) |> Option.exists _.Effect.IsHealing)
                && List.contains patient targets
            | UseFeature(_, Some target) -> target = patient && patient <> action.Actor
            | _ -> false)
        |> Option.map _.Actor
        |> Option.defaultValue patient

    let placeOf healer = turnOrder |> List.tryFindIndex ((=) healer)

    // Each patient healed, with the dice that follow their `Healed` when the log has them.
    let healed =
        let rec after events =
            match events with
            | [] -> []
            | Healed(patient, amount, _) :: rest when amount > 0 ->
                let dice =
                    rest
                    |> List.takeWhile (function
                        | Healed(other, _, _) -> other <> patient
                        | _ -> true)
                    |> List.tryPick (function
                        | HealingRolled(other, sides, faces, modifier) when other = patient ->
                            Some(sides, faces, modifier)
                        | _ -> None)

                (patient, amount, dice) :: after rest
            | _ :: rest -> after rest

        after page.Events

    if page.Events |> List.exists _.IsLongRestEnded then
        views
    else
        healed
        |> List.fold
            (fun (views: RollView list) (patient, amount, dice) ->
                let healer = healerOf patient

                let faces, modifier =
                    match dice with
                    | Some(_, faces, modifier) -> faces, modifier
                    | None -> [], 0

                let line =
                    { Who = Strangers.heading (name healer)
                      What = if healer = patient then "is healed" else $"heals {name patient}"
                      Faces = faces
                      Sides = dice |> Option.map (fun (sides, _, _) -> sides)
                      Kept = 0
                      Modifier = modifier
                      Total = List.sum faces + modifier
                      Against = ""
                      Outcome = "healed"
                      Damage = None
                      DamageDice = None
                      Regained = Some amount
                      Reason = None
                      Working = Workings.healing context healer patient amount dice
                      Side = page.Round |> Option.bind (fun _ -> sideOf healer) |> Option.map sideWord
                      Turn = page.Round |> Option.map (fun _ -> Id.character healer)
                      Round = page.Round }

                // Before the first turn that comes after the healer's.
                let isLater (view: RollView) =
                    match view.Turn, placeOf healer with
                    | Some turn, Some place -> placeOf (CharacterId turn) |> Option.exists (fun other -> other > place)
                    | _ -> false

                let at = views |> List.tryFindIndex isLater |> Option.defaultValue views.Length
                views |> List.insertAt at line)
            views

/// One page's dice, given the world before it (for the fight as it ran on that page) and `world`, the story's latest
/// world (for names). On a round page, the order of battle is the fight's order during the page (its last state, so
/// a fight won on this page still shows), each with their health as the page ends; hidden combatants are left out.
let pageDice (rename: string -> string) (world: World) (before: World) (page: Page) : PageDice =
    let context: Workings.Context =
        { Before = before
          After = Evolve.fold before page.Events
          Events = page.Events
          Actions = page.Actions }

    match page.Round with
    | None ->
        { Number = page.Number
          Rolls =
            rollViewsIn false world None (fun _ -> None) (sureHits before page) context (toldRolls rename before page)
            |> withHolds (fun _ -> None) world context page
            |> withHarm (fun _ -> None) world page
            |> withHealing (fun _ -> None) [] world context page
          Round = None
          Order = None }
    | Some _ ->
        let worlds = page.Events |> List.scan Evolve.evolve before
        let after = List.last worlds
        let combat = worlds |> List.choose _.Combat |> List.tryLast
        let order = combat |> Option.map _.Order |> Option.defaultValue []
        let defaulted = page.Defaulted |> Option.defaultValue []

        let sideOf id =
            order
            |> List.tryFind (fun combatant -> combatant.Id = id)
            |> Option.map _.Side
            |> Option.orElse (Some(if List.contains id before.Party then PartySide else FoeSide)) // left the fight

        let name id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

        let view (combatant: Combatant) =
            after.Characters.TryFind combatant.Id
            |> Option.filter (fun character -> not (character.Tags.Contains "hidden"))
            |> Option.map (fun character ->
                { Id = Id.character combatant.Id
                  Name = Strangers.heading (name combatant.Id)
                  Side = sideWord combatant.Side
                  Health = healthWord character
                  Zone = combatant.Zone |> Option.filter (fun _ -> character.Life <> Dead) |> Option.map Zone.words
                  Defaulted = if List.contains combatant.Id defaulted then byCode page combatant.Id else None })

        let isWarding = worlds |> List.exists (_.Characters.Values >> Seq.exists (Active.isUnder "sanctuary"))

        { Number = page.Number
          Rolls =
            rollViewsIn isWarding world page.Round sideOf (sureHits before page) context (toldRolls rename before page)
            |> withHolds sideOf world context page
            |> withHarm sideOf world page
            |> withHealing sideOf (order |> List.map _.Id) world context page
          Round = page.Round
          Order = combat |> Option.map (fun combat -> combat.Order |> List.choose view) }

let headerView (header: StoryHeader) : HeaderView =
    { Id = header.Id
      Title = header.Title
      Created = header.Created
      Parent = header.Parent
      Cover = None
      Style = header.Style
      Difficulty = header.Difficulty
      Follows = header.Follows
      MayFollow = false }

/// The header with its cover, when `onDisk` says it is drawn (#38).
let headerDrawn (onDisk: string -> bool) (header: StoryHeader) : HeaderView =
    { headerView header with
        Cover = Some Illustrate.coverPath |> Option.filter onDisk }

/// What a picture was drawn from tells the browser one drawing from another; its words hold what the storyteller alone knows of the
/// people in it.
let private versionOf (prompt: string) =
    SHA256.HashData(Encoding.UTF8.GetBytes prompt) |> Convert.ToHexStringLower |> _.Substring(0, 12)

/// A page as the players may see it: without its committed events, which carry the DM's notebook and hidden
/// exits (everything the page needs from them is in the view's other fields), and without the Resolver's raw
/// answer (its ops, the rules' rejections, the first attempt's, and the beat, which plans what the players have not
/// yet seen), and without its timings: which questions a page asked can give away the arc (#224), and only the DM
/// screen reads them. What code and the Resolver wrote of its `strangers` tells no name (#582).
let forPlayers (strangers: Strangers.Strangers) (page: Page) : Page =
    let veil = Strangers.veilPage strangers page.Number

    { page with
        Summary = page.Summary |> veil |> BookCaption.ofSummary
        Shot = page.Shot |> Option.map (fun shot -> { shot with Shot = veil shot.Shot })
        Chronicle =
            page.Chronicle
            |> Option.map (fun chronicle ->
                { chronicle with
                    ThesePages = Strangers.veil strangers chronicle.ThesePages
                    WholeStory = "" })
        // The page shows its deals from the journal (`JournalEntry.Deals`).
        Counter = None
        // The Interpreter's reading and its reasons (`Refusals`): the page draws its dice from the view's own.
        Actions = []
        Rolls = []
        ImagePrompt = page.ImagePrompt |> Option.map versionOf
        Events = []
        Requested = []
        Rejected = []
        FirstOps = None
        FirstRejected = None
        Beat = ""
        // The DM's notebook after the page (#30) is never the players'.
        Plotted = None
        Arced = None
        Interpreted = None
        Cast = None
        Setting = None
        Timings = Map.empty
        // An aside's question and answer are the table's; its ops and rejections (a refused fact's key) are the DM's.
        Asides =
            page.Asides
            |> Option.map (
                List.map (fun aside ->
                    { aside with
                        Requested = []
                        Rejected = []
                        Events = [] })
            ) }

/// A turn's event as the players may see it: the finished page through `forPlayers`, the Resolver's beat and the
/// count of refused ops left out. `before`: the pages that the turn follows.
let eventForPlayers (before: Page list) (event: Shared.TurnEvent) : Shared.TurnEvent =
    let rename words = Strangers.rename (Strangers.ofPages before) words

    match event with
    | Shared.PageReady page ->
        let pages = (before |> List.filter (fun one -> one.Number < page.Number)) @ [ page ]
        Shared.PageReady(forPlayers (Strangers.ofPages pages) page)
    | Shared.PictureReady picture ->
        Shared.PictureReady
            { picture with
                ImagePrompt = versionOf picture.ImagePrompt
                Timings = Map.empty }
    // The pipeline has veiled these: only it knows whom the page brings.
    | Shared.Resolved(_, summary, _, shot) -> Shared.Resolved("", BookCaption.ofSummary summary, 0, shot)
    | Shared.Rolled words -> Shared.Rolled(rename words)
    | Shared.Questioned(question, invites) -> Shared.Questioned(rename question, invites)
    | Shared.Failed why -> Shared.Failed(rename why)
    // The page asks the story again for these: their words go nowhere.
    | Shared.Interpreted _ -> Shared.Interpreted []
    | Shared.ChronicleReady line ->
        Shared.ChronicleReady
            { line with
                Chronicle =
                    { line.Chronicle with
                        ThesePages = ""
                        WholeStory = "" } }
    | other -> other

/// The ids of what the DM's arc made (#211) that no page has named yet (PlayersView.unrevealed, #238): the players do
/// not know them, so the book hides them, and every way to them, until a page does.
let private unnamedArcMade (pages: Page list) (world: World) =
    PlayersView.unrevealed pages "" world
    |> Set.map (fun entity ->
        match entity with
        | EntityRef.Character id -> Id.character id
        | EntityRef.Location id -> Id.location id
        | EntityRef.Item id -> Id.item id
        | EntityRef.Quest id -> Id.quest id)

/// After a name in what a model reads (#311, as Slice.bracket): " (they/them)".
let bracket (written: string option) =
    written |> Option.map (fun pronouns -> $" ({pronouns})") |> Option.defaultValue ""

/// The sheet the suggester and the asker read, written from the players' view only (never from the model's state slice, which
/// holds hidden exits, people's attitudes and hit points, facts and lore).
let playersSheet
    (title: string)
    (clockText: string)
    (weather: string)
    (party: MemberView list)
    (places: PlaceView list)
    (quests: QuestView list)
    =
    // ASCII hyphen on purpose: this sheet is model input (the suggester); the page uses Bound.signed's true minus.
    let signed value = if value >= 0 then $"+{value}" else string value

    let memberLines (character: MemberView) =
        let className = character.ClassName |> Option.map (fun name -> $"{name} ") |> Option.defaultValue ""

        let abilities =
            character.Abilities
            |> List.map (fun ability -> $"{ability.Key} {ability.Score} ({signed ability.Modifier})")
            |> String.concat ", "

        let skills =
            character.Skills
            |> List.map (fun skill -> $"{skill.Name} {signed skill.Bonus}")
            |> String.concat ", "

        let conditions =
            if character.Conditions.IsEmpty then "" else $"""; {String.concat ", " character.Conditions}"""

        let items =
            character.Items
            |> List.map (fun item ->
                let count = if item.Quantity > 1 then $" x{item.Quantity}" else ""
                let worn = if item.Equipped then " (equipped)" else ""

                let inside =
                    item.Inside |> Option.map (fun container -> $" (in {container})") |> Option.defaultValue ""

                let holds =
                    // What is left of a pack from a kit (`Packs.told`): only its note begins so.
                    match item.Description.LastIndexOf "holds " with
                    | at when at >= 0 && not (Srd.packContents item.Name).IsEmpty -> $" ({item.Description[at..]})"
                    | _ -> ""

                $"{item.Name}{count}{worn}{inside}{holds}")
            |> String.concat ", "

        [ $"- {character.Name}{bracket character.Pronouns}, {className}level {character.Level} ({character.Life}{conditions}): HP {character.Hp}/{character.HpMax}, AC {character.ArmorClass}, {Gold.words character.Purse}"
          $"  {abilities}"
          if skills <> "" then
              $"  Skills: {skills}"
          if items <> "" then
              $"  Carrying: {items}" ]

    let placeLines (place: PlaceView) =
        $"- {place.Name}: {place.Description}"
        :: [ for exit in place.Exits -> $"  Exit: {exit.Label} -> {exit.ToName}" ]

    let questLine (quest: QuestView) =
        let outcome = quest.Outcome |> Option.map (fun outcome -> $" ({outcome})") |> Option.defaultValue ""
        let notes = if quest.Notes.IsEmpty then "" else $""" Notes: {String.concat " " quest.Notes}"""
        $"""- {quest.Title}, {quest.Status}{outcome}: {quest.Goal.TrimEnd('.')}.{notes}"""

    let section heading lines = if List.isEmpty lines then [] else "" :: heading :: lines
    let here, elsewhere = places |> List.partition _.Here

    [ title
      $"TIME: {clockText}. WEATHER: {weather}."
      ""
      "PARTY:"
      yield! party |> List.collect memberLines
      yield! section "HERE:" (here |> List.collect placeLines)
      yield! section "OTHER KNOWN PLACES:" (elsewhere |> List.collect placeLines)
      yield! section "QUESTS:" (quests |> List.map questLine) ]
    |> String.concat "\n"

/// What the player wrote for a page, a command in words. Read as play read it, from the players' view of the world before
/// the page: nobody the pages had not named is named here.
let private headingOf (pages: Page list) (before: World) (page: Page) =
    if Commands.isOrder before page.Input then
        let earlier = pages |> List.takeWhile (fun earlier -> earlier.Number < page.Number)
        Commands.inWords (Strangers.known earlier before) page.Input
    else
        page.Input

/// The story as the book shows it; `portraitsOf` gives a character's drawn portraits, oldest first (none: not drawn).
let ofStoryWithPortraits (portraitsOf: CharacterId -> string list) (story: Store.Story) : StoryView =
    let strangers = Strangers.ofStory story.Pages story.World
    let world = Strangers.hide strangers story.World
    let shown = story.Pages |> List.map (forPlayers strangers)
    let visited = story.Pages |> Seq.collect Evolve.pageEvents |> Evolve.visited
    let unnamed = unnamedArcMade story.Pages story.World
    let hiddenPlaces = PlayersView.unfound world visited

    let chapters =
        Chapters.ofPages story.Pages
        |> List.map (fun chapter ->
            { chapter with
                Title = Strangers.veil strangers chapter.Title })

    let people =
        Bestiary.people (portraitsOf >> List.tryLast) story.Pages
        |> List.filter (fun person -> not (unnamed.Contains person.Id))

    // Each page's dice from the world before it (a round page's order of battle is that page's fight), and the levels
    // gained on it (#595).
    let dice, gained, headings =
        story.Pages
        |> List.mapFold
            (fun before page ->
                let after = Evolve.fold before (Evolve.pageEvents page)

                let gained =
                    [ for id in before.Party do
                          match before.Characters.TryFind id, after.Characters.TryFind id with
                          | Some was, Some now -> yield! Powers.brought was now |> Option.toList
                          | _ -> ()
                      for event in page.Events do
                          match event with
                          | CompanionJoined who ->
                              let name = Strangers.rename strangers who.Name
                              yield! Powers.tookUp name (before.Characters.TryFind who.Id) who |> Option.toList
                          | _ -> () ]

                (pageDice (Strangers.rename strangers) world before page, gained, headingOf story.Pages before page),
                after)
            Evolve.empty
        |> fst
        |> List.unzip3

    let party =
        world.Party
        |> List.choose (fun id -> World.tryCharacter id world)
        |> List.map (Strangers.asKnown strangers world story.Pages >> memberView portraitsOf world)

    let quests =
        world.Quests.Values
        |> Seq.map questView
        |> Seq.sortBy (fun quest -> quest.Status <> "active")
        |> Seq.toList

    let places =
        world.Locations.Values
        |> Seq.filter (fun location ->
            not (hiddenPlaces.Contains location.Id)
            && (visited.Contains location.Id || not (unnamed.Contains(Id.location location.Id))))
        |> Seq.map (placeView world visited)
        |> Seq.map (fun place ->
            { place with
                Exits = place.Exits |> List.filter (fun exit -> not (unnamed.Contains exit.To)) })
        |> Seq.sortBy (fun place -> not place.Here, place.Name)
        |> Seq.toList

    let map = mapView story.Pages world

    { Header =
        { headerView story.Header with
            MayFollow = Sequel.mayFollow world }
      Pages = shown
      TableSheet = playersSheet story.Header.Title (clock world.Clock) world.Weather party places quests
      Party = party
      Quests = quests
      Map = map
      Going =
        world.Going
        |> Option.filter (fun toward ->
            map.Places |> List.exists (fun place -> place.Id = Id.location toward && place.SetOut))
        |> Option.map (fun toward ->
            { Id = Id.location toward
              Name = world.Locations[toward].Name })
      Demand =
        Ransom.stands world
        |> Option.bind (fun ransom ->
            Ransom.speaker world ransom
            |> Option.map (fun robber ->
                { By = Strangers.heading robber.Name
                  Sum = Gold.words ransom.Sum }))
      Journal =
        List.zip3 story.Pages shown (List.zip gained headings)
        |> List.map (fun (page, shown, (gained, heading)) ->
            { Number = page.Number
              Input = heading
              Summary = BookCaption.ofSummary shown.Summary
              Asides =
                page.Asides
                |> Option.defaultValue []
                |> List.map (fun aside ->
                    { Question = aside.Question
                      Answer = aside.Answer })
              Deals =
                page.Counter
                |> Option.defaultValue []
                |> CounterEntry.standing
                |> List.choose (fun entry ->
                    entry.Line
                    |> Option.map (fun line ->
                        { Trader = Strangers.heading world.Characters[entry.Trader].Name
                          Line = Strangers.rename strangers line }))
              Gained = gained
              Lasts = Powers.lasting world page
              Chronicle =
                shown.Chronicle
                |> Option.map (fun chronicle ->
                    { From = chronicle.From
                      Through = page.Number
                      Text = chronicle.ThesePages }) })
      Chapters = chapters
      Recap = Recap.ofPages shown chapters
      Ended = World.partyDead world || StoryArc.closed world
      Fighting = world.Combat.IsSome
      PlateToCome = false
      Unfinished = false
      Missing = []
      Draws = false
      Dice = dice
      Moods = MusicMoods.ofPages story.Pages |> List.map MusicMoods.key
      Names =
        (party |> List.map (fun character -> character.Id, character.Name))
        @ (people |> List.map (fun person -> person.Id, person.Name))
        |> Map.ofList
      Clock = clock world.Clock
      Weather = world.Weather
      People = people }

/// The story with one portrait per character at most; `portraitOf` says where it is (None: not drawn).
let ofStoryWith (portraitOf: CharacterId -> string option) (story: Store.Story) =
    ofStoryWithPortraits (portraitOf >> Option.toList) story

/// The story with every look's portrait that `onDisk` says was drawn (Portraits.paths; relative to the story folder).
let ofStoryDrawn (onDisk: string -> bool) (story: Store.Story) =
    let paths = Portraits.paths story.Pages

    let view =
        ofStoryWithPortraits (fun id -> paths |> Map.tryFind id |> Option.defaultValue [] |> List.filter onDisk) story

    { view with
        Header =
            { headerDrawn onDisk story.Header with
                MayFollow = view.Header.MayFollow } }

/// The story with no portraits (tests, and stories never illustrated).
let ofStory (story: Store.Story) = ofStoryWith (fun _ -> None) story

// ---------- The new-story wizard's class data ----------

type SkillChoice = { Key: Skill; Name: string }

/// What the wizard's page needs to offer a class (the rules stay in Core.Creation; the page only offers them).
type ClassView =
    {
        Key: string
        Name: string
        /// What it is like to play (#596).
        Plays: string
        HitDie: int
        Saves: string list
        SkillCount: int
        Skills: SkillChoice list
        Expertise: int
        /// The SRD's suggested placement of the Standard Array.
        Suggested: AbilityScores
        Kit: string list
        GoldGp: int
    }

/// An ability as the wizard offers it: `Field` is its name in AbilityScores (the placed array).
type AbilityChoice =
    { Key: Ability
      Name: string
      Field: string }

/// An art style preset as the wizard offers it (#10): its prompt stays on the server.
type StyleView = { Key: string; Name: string }

/// A difficulty as the wizard offers it (#154): what it changes, in a line.
type DifficultyView =
    { Key: StoryDifficulty
      Name: string
      About: string }

/// Pronouns as the wizard offers them (#311).
type PronounsView = { Key: Pronouns; Name: string }

/// A question of the quest builder (#222).
type QuestionView =
    { Topic: Brief.Topic; Question: string }

type ScaleView =
    { Key: StoryScale
      Name: string
      About: string }

/// Everything the wizard's page offers, from Core: the page holds no rules of its own.
type CreationView =
    {
        Classes: ClassView list
        /// A hero's pronouns (#311): the player always chooses, so there is no default.
        Pronouns: PronounsView list
        Abilities: AbilityChoice list
        StandardArray: int list
        /// The art style presets (#10), the default first; the new-story request names one by its key.
        Styles: StyleView list
        /// The difficulties (#154), gentlest first; the new-story request names one by its key.
        Difficulties: DifficultyView list
        /// The difficulty the wizard starts on (#154): Normal.
        Difficulty: StoryDifficulty
        /// The quest builder's questions (#222), in the order they are asked, then its scales.
        Questions: QuestionView list
        Scales: ScaleView list
        MaxAnswer: int
        MaxParty: int
        MaxTitle: int
        MaxName: int
        MaxLine: int
    }

/// The twelve SRD classes the wizard offers.
let classes: ClassView list =
    Srd.classes
    |> List.choose (fun data ->
        match Creation.suggested data.Key, Creation.kit data.Key with
        | Some suggested, Some kit ->
            Some
                { Key = data.Key
                  Name = data.Name
                  Plays = Creation.playsLike data.Key
                  HitDie = data.HitDie
                  Saves = data.Saves |> List.map string
                  SkillCount = data.SkillCount
                  Skills =
                    data.SkillChoices
                    |> List.map (fun skill ->
                        { Key = skill
                          Name = Commands.skillName skill })
                  Expertise = Creation.expertiseCount data.Key
                  Suggested = suggested
                  Kit = kit.Gear |> List.map _.Name
                  GoldGp = kit.GoldGp }
        | _ -> None)

/// The wizard's offer.
let creation: CreationView =
    { Classes = classes
      Pronouns =
        [ Pronouns.She; Pronouns.He; Pronouns.They; Pronouns.It ]
        |> List.map (fun pronouns ->
            { Key = pronouns
              Name = Pronouns.written pronouns })
      Abilities =
        [ Strength, "Str"
          Dexterity, "Dex"
          Constitution, "Con"
          Intelligence, "Int"
          Wisdom, "Wis"
          Charisma, "Cha" ]
        |> List.map (fun (ability, field) ->
            { Key = ability
              Name = string ability
              Field = field })
      StandardArray = Creation.standardArray
      Styles = Illustrate.styles |> List.map (fun preset -> { Key = preset.Key; Name = preset.Name })
      Difficulties =
        [ { Key = StoryDifficulty.Gentle
            Name = "Gentle"
            About = "Fewer and weaker foes. Once a fight, a blow that would fell a hero leaves them at 1 hit point." }
          { Key = StoryDifficulty.Normal
            Name = "Normal"
            About = "A fair fight: foes about as strong as the party." }
          { Key = StoryDifficulty.Hard
            Name = "Hard"
            About = "Dangerous foes: more of them, or stronger." } ]
      Difficulty = StoryDifficulty.Normal
      Questions =
        Brief.topics
        |> List.map (fun topic ->
            { Topic = topic
              Question = Brief.question topic })
      Scales =
        [ { Key = StoryScale.Short
            Name = "A short tale"
            About = "Fewer turns before each act comes to its point." }
          { Key = StoryScale.Full
            Name = "A full book"
            About = "The usual length." }
          { Key = StoryScale.Campaign
            Name = "A long campaign"
            About = "Many more turns before each act comes to its point." } ]
      MaxAnswer = Brief.maxWords
      MaxParty = Creation.maxParty
      MaxTitle = Creation.maxTitle
      MaxName = Creation.maxName
      MaxLine = Creation.maxLine }
