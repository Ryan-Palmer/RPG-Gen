/// How the party learns where an act leads (#486, docs/design/clues-heal.md section 3), in two steps: the opening gives the
/// reason and sends them to somebody near by, who tells of the act's place. Two more can tell of it elsewhere. Code decides who
/// can tell, when it is due and when somebody is lost; the model writes the words. What the players know is read from the
/// pages, never from the plan. Pure.
module RPGGen.Core.Leads

open System.Text.RegularExpressions

/// The arc writer's drafts.
[<RequireQualifiedAccess>]
module LeadDraft =
    /// Somebody new at a new place near by.
    type Lead =
        { Reason: string
          Place: string
          Who: string
          Role: string
          Pronouns: Pronouns option
          Says: string }

    /// One more who can tell of the act's place: an id from the list.
    type Pointer = { Holder: string; Says: string }

/// How many can tell of the act's place at once.
let pointers = 3

/// The most that a draft may choose between.
let private maxCarriers = 8

/// The longest reason: one line of the journal.
let private maxReason = 120

/// The act in play and the place its turning point waits at, until it is told.
type Destination =
    {
        Act: int
        Entry: CastEntry
        Far: bool
        /// The place is another part of the building or vessel the story is in.
        Indoors: bool
    }

    /// None until the place is made.
    member destination.Place =
        match StoryArc.entityOf destination.Entry with
        | Some(Location place) -> Some place
        | _ -> None

let destination (world: World) : Destination option =
    match world.Arc with
    | Some arc when arc.Closed.IsNone ->
        StoryArc.current arc
        |> Option.bind (fun act ->
            StoryArc.turnOf act.Number arc
            |> Option.filter StoryArc.waiting
            |> Option.bind _.Goal
            |> Option.bind (fun goal ->
                StoryArc.tryCast goal.Place arc
                |> Option.map (fun entry ->
                    { Act = act.Number
                      Entry = entry
                      Far = goal.Far
                      Indoors = (goal.Reach = Reach.Rooms) })))
    | _ -> None

/// The act's place while no page has named it.
let private unnamed (pages: Page list) (world: World) : Destination option =
    destination world
    |> Option.filter (fun destination ->
        not (PlayersView.couldRead pages destination.Entry.Name)
        && destination.Place <> Some world.PartyLocation)

/// Whether a line of the DM's notes would give the act's place away: none may, but the one of somebody who tells of it.
let givesAway (pages: Page list) (world: World) (line: string) =
    unnamed pages world
    |> Option.exists (fun destination -> PlayersView.namesWhole destination.Entry.Name line)

/// Whoever or whatever can no longer tell: dead, an enemy or fled; destroyed or gone.
let private lost (world: World) (pointer: Pointer) =
    match pointer.Holder with
    | Character id ->
        World.tryCharacter id world
        |> Option.forall (fun who -> who.Life = Dead || who.Attitude = Hostile || who.Tags.Contains "fled")
    | Location id -> not (world.Locations.ContainsKey id)
    | Item id -> World.tryItem id world |> Option.forall _.Tags.Contains("destroyed")
    | Quest _ -> true

/// A page has sent the party to the lead: it named the place where the lead is to be found.
let private sent (pages: Page list) (world: World) (lead: Lead) =
    PlayersView.couldRead pages (World.placeName world lead.At)

/// Who or what tells it, by name.
let holderName (world: World) (pointer: Pointer) =
    match pointer.Holder with
    | Character id -> World.tryCharacter id world |> Option.map _.Name
    | Location id -> world.Locations.TryFind id |> Option.map _.Name
    | Item id -> World.tryItem id world |> Option.map _.Name
    | Quest _ -> None
    |> Option.defaultValue "somebody"

/// Those the party is with who can tell of the act's place, as the world has it.
let private present (world: World) (lead: Lead) =
    lead.Pointers
    |> List.filter (fun pointer ->
        not (lost world pointer)
        && match pointer.Holder with
           | Character id -> Notebook.reachable world (WithPerson id)
           | Location id -> id = world.PartyLocation
           | Item id -> Notebook.reachable world (OnThing id)
           | Quest _ -> false)

/// Who tells the party of the act's place on the page that answers `input`. The party is with them when the world says so,
/// or when the player's own words name the first once a page has sent the party there: Core's place is often a page late
/// (#435).
let private teller (pages: Page list) (world: World) (input: string) (lead: Lead) =
    present world lead
    |> List.tryHead
    |> Option.orElseWith (fun () ->
        List.tryHead lead.Pointers
        |> Option.filter (fun pointer ->
            sent pages world lead
            && not (lost world pointer)
            && PlayersView.named (holderName world pointer) input))

// ---------- What the next page is asked for ----------

/// How far the act's place is from the party, in the words of the map's slip (`Road.farOff`), which tells it once a page has
/// named the place. The slip says nothing of a short walk, or while no way that the party knows leads there.
let private distance (pages: Page list) (world: World) (destination: Destination) =
    let slip =
        destination.Place
        |> Option.bind (fun place ->
            let known = Road.known pages world

            Road.farOff
                { known with
                    Unknown = known.Unknown.Remove place }
                world
                place)

    let near =
        world.Ways
        |> List.exists (fun way ->
            way.Miles <= 3 && (Some way.One = destination.Place || Some way.Other = destination.Place))

    match slip with
    | Some far -> far
    // Another part of one building or vessel has no miles.
    | None when near || destination.Indoors -> "a short walk away"
    | None when destination.Far -> "several days on foot"
    | None -> "some hours on foot"

/// What the next page may tell of the way.
[<RequireQualifiedAccess>]
type Due =
    /// The reason, and who to ask and where: until a page has named where. `near`: a way leads there from here.
    | Send of reason: string * who: string * at: string * near: bool
    /// Somebody (`isPerson`), or a place or thing, that the party is with, and what the party learns there of the act's place:
    /// until a page has named it.
    | Tell of who: string * isPerson: bool * says: string * place: string * distance: string

/// The line due on the page after `pages`, answering `input`. Nothing in a fight or during a side quest.
let due (pages: Page list) (world: World) (input: string) : Due option =
    match unnamed pages world with
    | Some destination when world.Combat.IsNone && world.Serving.IsNone ->
        world.Leads.TryFind destination.Act
        |> Option.bind (fun lead ->
            match teller pages world input lead, List.tryHead lead.Pointers with
            | Some pointer, _ ->
                Some(
                    Due.Tell(
                        holderName world pointer,
                        pointer.Holder.IsCharacter,
                        pointer.Says,
                        destination.Entry.Name,
                        distance pages world destination
                    )
                )
            | None, Some pointer when not (sent pages world lead) ->
                let near =
                    world.Locations.TryFind world.PartyLocation
                    |> Option.exists (_.Exits >> List.exists (fun way -> way.To = lead.At))

                Some(Due.Send(lead.Reason, holderName world pointer, World.placeName world lead.At, near))
            | _ -> None)
    | _ -> None

// ---------- Laying and mending ----------

/// What is missing after a page.
[<RequireQualifiedAccess>]
type Want =
    /// The act has no lead, or lost it before a page told of it: somebody new near by.
    | New
    /// One more who can tell, out of these. `first`: in place of the lead the party was sent to, so only what they find there.
    | More of carriers: (EntityRef * string) list * first: bool

/// Everybody and every place that could tell of the act's place and does not yet: known to the players, not where the party is
/// now (or the page would tell at once), not at the act's place, not behind the act.
let private carriers (pages: Page list) (world: World) (destination: Destination) (lead: Lead) =
    let seen = PlayersView.seen pages "" world
    let held = lead.Pointers |> List.map _.Holder |> Set.ofList

    let behind =
        world.Arc
        |> Option.bind (StoryArc.tryAct destination.Act)
        |> Option.bind _.Front.Owner
        |> Option.bind (fun key -> world.Arc |> Option.bind (StoryArc.tryCast key))
        |> Option.bind StoryArc.entityOf

    let elsewhere place = place <> world.PartyLocation && Some place <> destination.Place

    [ for person in world.Characters.Values do
          if
              person.Kind = NonPlayer
              && elsewhere person.Location
              && not (List.contains person.Id world.Party)
              && PlayersView.showsCharacter seen person.Id
          then
              Character person.Id, person.Name
      for place in world.Locations.Values do
          if elsewhere place.Id && place.Id <> lead.At && not (seen.Unknown.Contains place.Id) then
              Location place.Id, place.Name ]
    |> List.filter (fun (entity, _) ->
        not (held.Contains entity)
        && Some entity <> behind
        && not (lost world { Holder = entity; Says = "" }))
    |> List.truncate maxCarriers

/// What the party finds where it was sent: whoever is there, and the place itself, so the list is never empty.
let private atLead (world: World) (lead: Lead) =
    [ for person in world.Characters.Values do
          if
              person.Kind = NonPlayer
              && person.Location = lead.At
              && not (List.contains person.Id world.Party)
              && not (
                  lost
                      world
                      { Holder = Character person.Id
                        Says = "" }
              )
          then
              Character person.Id, person.Name
      Location lead.At, World.placeName world lead.At ]
    |> List.truncate maxCarriers

/// What is to be written after the last of `pages`, if anything: one thing a page, nothing once a page has named the place,
/// and nothing in a fight, on the road or during a side quest.
let wanted (pages: Page list) (world: World) : Want option =
    unnamed pages world
    |> Option.filter (fun _ ->
        world.Combat.IsNone && world.Serving.IsNone && not (World.isRoadside world world.PartyLocation))
    |> Option.bind (fun destination ->
        match world.Leads.TryFind destination.Act with
        | None -> Some Want.New
        | Some lead ->
            match lead.Pointers with
            | first :: _ when not (lost world first) ->
                let live = lead.Pointers |> List.filter (lost world >> not)

                match carriers pages world destination lead with
                | choices when live.Length < pointers && not choices.IsEmpty -> Some(Want.More(choices, false))
                | _ -> None
            | _ when sent pages world lead -> Some(Want.More(atLead world lead, true))
            | _ -> Some Want.New)

let private namesPlace (destination: Destination) (text: string) = PlayersView.namesWhole destination.Entry.Name text

/// A reason as it is kept: it follows "We think we must".
let private reasonOf (text: string) =
    Regex
        .Replace(
            Notebook.tidy text,
            @"^((we|they|the party) )?(think |believe )?((we|they|the party) )?(must |need to |have to |to )",
            "",
            RegexOptions.IgnoreCase
        )
        .TrimEnd('.')

/// The events that lay a new lead near the party on page `page`: the new place a short walk away, somebody there, and the
/// record. Each problem is a line for the retry.
let ofDraft (world: World) (page: int) (draft: LeadDraft.Lead) : Result<Event list, string list> =
    match destination world with
    | None -> Error [ "the act has no place" ]
    | Some destination ->
        let reason = reasonOf draft.Reason
        let place = Notebook.tidy draft.Place
        let who = Notebook.tidy draft.Who
        let role = Notebook.tidy draft.Role
        let says = Notebook.tidy draft.Says

        let taken (name: string) =
            let names =
                [ yield! world.Locations.Values |> Seq.map _.Name
                  yield! world.Characters.Values |> Seq.map _.Name
                  yield! world.Items.Values |> Seq.map _.Name
                  yield! world.Arc |> Option.map (_.Cast >> List.map _.Name) |> Option.defaultValue [] ]

            names |> List.exists (StoryArc.sameName name)

        let secret (field: string) (text: string) =
            [ if namesPlace destination text then
                  $"{field} must not name {destination.Entry.Name}: only Says does" ]

        let problems =
            [ if reason = "" then
                  "Reason is empty"
              if reason.Length > maxReason then
                  $"Reason is longer than {maxReason} characters"
              if place = "" || who = "" || role = "" then
                  "Place, Who and Role each need words"
              for name in [ place; who ] do
                  if name <> "" && taken name then
                      $"{name} is in the story already: use a new name"
              yield! secret "Reason" reason
              yield! secret "Place" place
              yield! secret "Who" who
              yield! secret "Role" role
              if not (namesPlace destination says) then
                  $"Says must name {destination.Entry.Name}" ]

        let entry kind name role =
            { Key = CastKey "lead"
              Kind = kind
              Name = name
              Role = role
              Wants = None
              Bound = None
              Safe = false
              Hub = None
              Pronouns = draft.Pronouns }

        if not problems.IsEmpty then
            Error problems
        else
            let made = CastMade.made (uint64 (486 + page)) world [ entry CastPlace place place ]

            let there =
                made
                |> List.tryPick (fun event ->
                    match event with
                    | LocationCreated location -> Some location.Id
                    | _ -> None)

            match there with
            | None -> Error [ $"{place} could not be made" ]
            | Some at ->
                let people =
                    CastMade.madeAt at (uint64 (487 + page)) (Evolve.fold world made) [ entry CastPerson who role ]

                people
                |> List.tryPick (fun event ->
                    match event with
                    | CharacterCreated person -> Some person.Id
                    | _ -> None)
                |> Option.map (fun person ->
                    made
                    // Another part of one building or vessel has no miles (#469).
                    @ (if destination.Indoors then
                           []
                       else
                           [ WayMeasured
                                 { One = world.PartyLocation
                                   Other = at
                                   Miles = 1
                                   Terrain = Terrain.Open } ])
                    @ people
                    @ [ LeadLaid(
                            destination.Act,
                            { Reason = reason
                              At = at
                              Pointers =
                                [ { Holder = Character person
                                    Says = says } ] }
                        ) ])
                |> Option.map Ok
                |> Option.defaultValue (Error [ $"{who} could not be made" ])

/// The id a draft picks a carrier by.
let carrierId (entity: EntityRef) =
    match entity with
    | Character id -> Id.character id
    | Location id -> Id.location id
    | Item id -> Id.item id
    | Quest id -> Id.quest id

/// The event that adds a drafted pointer; those lost go with it.
let withPointer
    (world: World)
    (choices: (EntityRef * string) list)
    (first: bool)
    (draft: LeadDraft.Pointer)
    : Result<Event list, string list> =
    match destination world, choices |> List.tryFind (fun (entity, _) -> carrierId entity = draft.Holder) with
    | Some destination, Some(entity, _) when world.Leads.ContainsKey destination.Act ->
        let says = Notebook.tidy draft.Says

        if not (namesPlace destination says) then
            Error [ $"Says must name {destination.Entry.Name}" ]
        else
            let lead = world.Leads[destination.Act]
            let live = lead.Pointers |> List.filter (lost world >> not)
            let added = { Holder = entity; Says = says }

            Ok
                [ LeadLaid(
                      destination.Act,
                      { lead with
                          Pointers = if first then added :: live else live @ [ added ] }
                  ) ]
    | _ -> Error [ "Holder must be an id from the list" ]

// ---------- The journal and the map ----------

/// A name inside a sentence: "at the Ferry House".
let private within (name: string) =
    if name.StartsWith("The ", System.StringComparison.Ordinal) then "the " + name.Substring 4 else name

/// What the party thinks the act asks of them, as far as the pages have told it.
type Belief =
    {
        Words: string
        /// Who told them, or who may know more.
        Source: string
        /// Where the ring on the map goes.
        Place: LocationId option
    }

/// The belief after `pages`: nothing until a page has sent the party to the lead or named the act's place.
let belief (pages: Page list) (world: World) : Belief option =
    destination world
    |> Option.bind (fun destination ->
        world.Leads.TryFind destination.Act |> Option.map (fun lead -> destination, lead))
    |> Option.bind (fun (destination, lead) ->
        let name = destination.Entry.Name

        match pages |> List.tryFindIndex (fun page -> PlayersView.couldRead [ page ] name) with
        | Some index ->
            let before = List.truncate index pages
            let page = pages[index]

            // Whoever told of it on that page: with the party before it, called by its input, or met on it.
            let told =
                [ before, page.Input; before @ [ page ], "" ]
                |> List.tryPick (fun (pages, input) ->
                    let then' = Evolve.ofPages pages

                    then'.Leads.TryFind destination.Act
                    |> Option.bind (teller pages then' input)
                    |> Option.map (fun pointer -> pointer, holderName then' pointer))

            Some
                { Words = $"We think we must {lead.Reason}, at {within name}."
                  Source =
                    match told with
                    | Some({ Holder = Character _ }, who) -> $"{who} told us."
                    | Some(_, what) -> $"We learned it at {within what}."
                    | None -> "We heard of it on the way."
                  Place = destination.Place }
        | None when sent pages world lead ->
            let who =
                lead.Pointers |> List.tryHead |> Option.map (holderName world) |> Option.defaultValue "Somebody"

            let where = World.placeName world lead.At
            let place = within where

            Some
                { Words = $"We think we must {lead.Reason}."
                  Source =
                    if who = where then
                        $"There may be more to learn at {place}."
                    else
                        $"{who} at {place} may know more."
                  Place = Some lead.At }
        | None -> None)
