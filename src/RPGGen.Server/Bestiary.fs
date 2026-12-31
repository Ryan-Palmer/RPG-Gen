/// The Bestiary ribbon: the non-player characters the party has met, as the party saw them. Players-safe by
/// construction: someone counts as met only on pages where they stood (not hidden) where the party stood, and
/// everything shown comes from those pages: their state as last seen, and what happened to them on pages the
/// party was there for. Never their concept (the DM's private notion of them), stats, hit points, tags, or
/// where they went after the party lost sight of them.
module RPGGen.Server.Bestiary

open System
open RPGGen.Core

/// Something the party saw happen to them, on a page.
type PersonNote = { Page: int; Text: string }

/// Someone here the party can talk to: they may be asked to join it (#224). `Barred`: why not now. `Animal`: known to be
/// one, which is won over and not asked (#319).
type AskView = { Barred: string option; Animal: bool }

type PersonView =
    {
        Id: string
        Name: string
        Visual: string
        /// "they/them" (#311); None for someone made before that.
        Pronouns: string option
        /// As last seen.
        Description: string
        /// hostile | indifferent | friendly, as last seen
        Attitude: string
        /// Turned friendly while the party was there.
        Befriended: bool
        /// alive | down | dead, as last seen
        Life: string
        /// slain | dead | fallen | fled | went (away: no enemy) | here | bound | waiting | parted
        Fate: string
        /// The page that sealed the fate (slain, dead, fallen, fled, went).
        FatePage: int option
        Met: int
        MetAt: string
        LastSeen: int
        LastSeenAt: string
        Notes: PersonNote list
        /// Their portrait, relative to the story folder, once it has been drawn.
        Portrait: string option
        /// None for someone who is not here, or cannot answer.
        Ask: AskView option
        /// The party can trade with them now (#328).
        Trades: bool
    }

let private placeName (world: World) = World.placeName world world.PartyLocation

/// A non-player character standing with the party, not hidden.
let private withParty (world: World) (id: CharacterId) =
    match World.tryCharacter id world with
    | Some character ->
        character.Kind = NonPlayer
        && character.Location = world.PartyLocation
        && not (character.Tags.Contains "hidden")
    | None -> false

/// One event of a page and the world on either side of it.
type private Moment =
    { Event: Event
      Before: World
      After: World }

/// One page, the world on either side of it, and its events one by one.
type private Step =
    { Page: Page
      Before: World
      After: World
      Moments: Moment list }

let private step (before: World) (page: Page) =
    // The page's events, its asides' among them (#120: a description told at the table).
    let events = Evolve.pageEvents page
    let worlds = events |> List.scan Evolve.evolve before

    { Page = page
      Before = before
      After = List.last worlds
      Moments =
        List.map3
            (fun event before after ->
                { Event = event
                  Before = before
                  After = after })
            events
            (List.take events.Length worlds)
            (List.tail worlds) }

let private steps (pages: Page list) =
    pages
    |> List.mapFold (fun world page -> let next = step world page in next, next.After) Evolve.empty
    |> fst

/// Hidden when the page ends: unseen for the whole page. A character the Resolver creates and then tags hidden
/// passes through an untagged moment between the two events; that moment must not count as meeting them.
let private hiddenAtEnd (id: CharacterId) (step: Step) =
    World.tryCharacter id step.After
    |> Option.exists (fun character -> character.Tags.Contains "hidden")

/// The events of a page that happened while they were with the party (just before or just after each one):
/// nothing that happened to them once the party had left them, or before the party arrived.
let private seenEvents (id: CharacterId) (step: Step) =
    if hiddenAtEnd id step then
        []
    else
        step.Moments |> List.filter (fun moment -> withParty moment.Before id || withParty moment.After id)

/// Every state of the world during a page: before it, and after each of its events.
let private states (step: Step) = step.Before :: (step.Moments |> List.map _.After)

/// The party saw them on this page.
let private seenOn (id: CharacterId) (step: Step) =
    not (hiddenAtEnd id step) && states step |> List.exists (fun world -> withParty world id)

/// Where the party stood with them on a page: the first or the last place they were together.
let private together (pick: (World -> bool) -> World list -> World option) (id: CharacterId) (step: Step) =
    states step
    |> pick (fun world -> withParty world id)
    |> Option.map placeName
    |> Option.defaultValue ""

/// The world as the party last saw them on a page: its end if they were still there, else just after the last
/// thing the party saw (they left, or the party did).
let private scene (id: CharacterId) (step: Step) =
    if withParty step.After id then
        step.After
    else
        seenEvents id step |> List.tryLast |> Option.map _.After |> Option.defaultValue step.Before


let private attitude =
    function
    | Hostile -> "hostile"
    | Indifferent -> "indifferent"
    | Friendly -> "friendly"

let private life =
    function
    | Alive -> "alive"
    | Down -> "down"
    | Dead -> "dead"

/// "SleightOfHand" -> "sleight of hand"
let private lowerWords (caseName: string) = (Text.spaced caseName).ToLowerInvariant()

/// The party members who struck them on a page (its attack rolls), by name.
let private struckBy (world: World) (id: CharacterId) (page: Page) =
    page.Rolls
    |> List.choose (function
        | Attacked(attacker, target, _, _, _, hit, _, _) when target = id && hit && List.contains attacker world.Party ->
            World.tryCharacter attacker world |> Option.map _.Name
        | _ -> None)
    |> List.distinct

/// Their own move took them from the party. Someone who comes to the party and is then left behind did not go off.
let private goesOff (id: CharacterId) (moment: Moment) =
    match moment.Event with
    | CharacterMoved(who, _) -> who = id && withParty moment.Before id && not (withParty moment.After id)
    | _ -> false

/// What the party saw happen to them on one page.
let private notesOn (known: Character -> string -> string) (id: CharacterId) (step: Step) : string list =
    seenEvents id step
    |> List.choose (fun moment ->
        match moment.Event with
        | AttitudeChanged(who, value) when who = id -> Some $"Turned {attitude value}"
        | DescriptionUpdated(Character who, text) when who = id ->
            // Not what the storyteller alone knows of them.
            World.tryCharacter id moment.After
            |> Option.map (fun person -> known person text)
            |> Option.filter ((<>) "")
        // An immunity, or a wound halved to nothing (#360).
        | Damaged(who, 0, _, reason, _) when who = id -> Some $"Not hurt by {reason}"
        | Damaged(who, amount, _, reason, _) when who = id -> Some $"Took {amount} damage ({reason})"
        | Healed(who, amount, _) when who = id && amount > 0 -> Some $"Healed {amount}"
        | LifeChanged(who, Dead) when who = id ->
            match struckBy step.After id step.Page with
            | [] -> Some "Died"
            | strikers -> Some $"Slain by {Names.joinAnd strikers}"
        | LifeChanged(who, Down) when who = id -> Some "Fell"
        | LifeChanged(who, Alive) when who = id -> Some "Back on their feet"
        | ConditionAdded(who, condition, _) when who = id -> Some $"Became {lowerWords (string condition)}"
        | ConditionRemoved(who, condition) when who = id -> Some $"No longer {lowerWords (string condition)}"
        | JoinRefused(who, _) when who = id -> Some "Would not join the party"
        | CompanionLeft(who, Hostile, _) when who = id -> Some "Turned against the party"
        | CompanionLeft(who, _, _) when who = id -> Some "Parted from the party"
        | CharacterMoved _ when goesOff id moment && not (withParty step.After id) -> Some "Left the party's sight"
        | _ -> None)

/// Something the party saw happen to them on a page.
let private saw (id: CharacterId) (step: Step) (happened: Event -> bool) =
    seenEvents id step |> List.exists (fun moment -> happened moment.Event)

let private died id step =
    saw id step (function
        | LifeChanged(who, Dead) -> who = id
        | _ -> false)

let private fell id step =
    saw id step (function
        | LifeChanged(who, Down) -> who = id
        | _ -> false)

/// They moved away from the party (fled, or went their way) on this page.
let private wentOff id (step: Step) = not (withParty step.After id) && seenEvents id step |> List.exists (goesOff id)

let private turnedFriendly id step =
    saw id step (function
        | AttitudeChanged(who, Friendly) -> who = id
        | _ -> false)

/// One person, from the pages the party saw them on (oldest first; at least one).
let private personView
    (known: Character -> string -> string)
    (portraitOf: CharacterId -> string option)
    (strangers: Strangers.Strangers)
    (now: World)
    (id: CharacterId)
    (first: Step, last: Step, seen: Step list)
    (character: Character)
    =
    let pageOf (step: Step) = step.Page.Number

    let fate, fatePage =
        match character.Life with
        | Dead ->
            let death = seen |> List.tryFindBack (died id)
            let slain = death |> Option.exists (fun step -> not (struckBy step.After id step.Page).IsEmpty)
            (if slain then "slain" else "dead"), death |> Option.map pageOf
        | Down -> "fallen", seen |> List.tryFindBack (fell id) |> Option.map pageOf
        // By the ropes alone: where the page that brought them together is lost, the party never saw this one tied (#599).
        | Alive when now.Bound.ContainsKey id -> "bound", None
        | Alive when withParty now id -> "here", None
        | Alive when now.Waiting.ContainsKey id -> "waiting", None
        | Alive when wentOff id last -> (if character.Attitude = Hostile then "fled" else "went"), Some(pageOf last)
        | Alive -> "parted", None

    // Words about this very person: a name in them would be theirs.
    let veil =
        if strangers.Called.ContainsKey id then Strangers.rename strangers else Strangers.veil strangers

    { Id = Id.character id
      Name =
        now.Characters.TryFind id
        |> Option.map _.Name
        |> Option.defaultValue character.Name
        |> Strangers.heading
      Visual = character.Visual
      Pronouns = character.Pronouns |> Option.map Pronouns.written
      Description = character.Description
      Attitude = attitude character.Attitude
      Befriended = character.Attitude = Friendly && seen |> List.exists (turnedFriendly id)
      Life = life character.Life
      Fate = fate
      FatePage = fatePage
      Met = pageOf first
      MetAt = together List.tryFind id first
      LastSeen = pageOf last
      LastSeenAt = together List.tryFindBack id last
      Notes =
        { Page = pageOf first
          Text = $"Met at {together List.tryFind id first}" }
        :: (seen
            |> List.collect (fun step ->
                notesOn known id step |> List.map (fun text -> { Page = pageOf step; Text = veil text })))
      Portrait = portraitOf id
      Ask =
        now.Characters.TryFind id
        |> Option.filter (Recruit.mayBeMeant now)
        |> Option.map (fun person ->
            { Barred = Recruit.problems now person |> List.tryHead
              Animal = World.isAnimal person })
      Trades = Trade.shopOf now id |> Result.isOk }

/// The plan's danger turns on the heroes once a page is written (`Menaces.rising`), and the next page is the first that can warn
/// of it. So that is when they turn here too: the player never reads it first in this list.
let private turnedWhenTold (pages: Page list) : Page list =
    let isTurn (event: Event) =
        match event with
        | AttitudeChanged(_, Hostile) -> true
        | _ -> false

    pages
    |> List.mapFold
        (fun turned page ->
            let now, rest = page.Arced |> Option.defaultValue [] |> List.partition isTurn

            { page with
                Events = turned @ page.Events
                Arced = page.Arced |> Option.map (fun _ -> rest) },
            now)
        []
    |> fst

/// Everyone the party has met, in the order they were met.
let people (portraitOf: CharacterId -> string option) (pages: Page list) : PersonView list =
    let pages = turnedWhenTold pages
    let steps = steps pages
    let now = steps |> List.tryLast |> Option.map _.After |> Option.defaultValue Evolve.empty

    // Whose name no page has told is called by their look (#582), and of everybody only what a page has told is shown.
    let strangers = Strangers.ofStory pages now
    let now = Strangers.hide strangers now
    let asKnown = Strangers.asKnown strangers now pages
    let knownPart = Strangers.knownPart strangers pages

    let planned = (PlayersView.seen pages "" now).ArcMade

    /// The pages since they are somebody to the players: for whom the plan made, from the first that names them. When none
    /// does, all of them: a page may show somebody without the name, and `StoryView` hides whom the players do not know.
    let known (character: Character) =
        if planned.Contains(EntityRef.Character character.Id) then
            steps
            |> List.skipWhile (fun step ->
                World.tryCharacter character.Id step.After
                |> Option.forall (fun person -> not (PlayersView.opensPerson step.After person step.Page.Narration)))
            |> fun named -> if named.IsEmpty then steps else named
        else
            steps

    now.Characters.Values
    |> Seq.filter (fun character -> character.Kind = NonPlayer)
    |> Seq.toList
    |> List.choose (fun character ->
        let seen = known character |> List.filter (seenOn character.Id)

        match seen with
        | [] -> None
        | first :: _ ->
            let last = List.last seen

            World.tryCharacter character.Id (scene character.Id last)
            |> Option.map (asKnown >> personView knownPart portraitOf strangers now character.Id (first, last, seen)))
    |> List.sortBy (fun person -> person.Met, person.Name)
