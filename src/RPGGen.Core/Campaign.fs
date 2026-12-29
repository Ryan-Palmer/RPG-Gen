/// A story written down beforehand (#515, docs/design/campaign-file.md): its plan, its places and who lives where, put into
/// the story whole on page 0. After that it is an ordinary story and needs the file no more.
/// Read strictly: what the planner's drafts are forgiven (a line cut short, a name nobody has), a file is refused for.
module RPGGen.Core.Campaign

type Clue =
    {
        /// What the party can see, hear or be told.
        Text: string
        /// The name of the place, person or thing that has it.
        At: string
    }

/// Something that happens at a place.
type Moment =
    {
        /// One page-sized sentence: what happens, never what the heroes do.
        What: string
        /// What the clues tell, with the place's name in it.
        Lead: string
        Place: string
        /// People and things of that place it cannot happen without.
        Needs: string list
        /// People and things from elsewhere that must be there too: it waits until the heroes bring them.
        Waits: string list
        Clues: Clue list
    }

/// What goes wrong if nobody does anything. It moves with the story, never by a count of pages (#339).
type Danger =
    {
        Name: string
        /// Somebody of the file, or "nobody".
        Owner: string
        Wants: string
        Steps: string list
    }

type Act =
    {
        Question: string
        Danger: Danger
        Events: Moment list
        /// The act ends with it.
        Big: Moment
    }

/// A place beside the start and what is next door to it.
type Place =
    {
        Name: string
        Description: string
        Visual: string
        Safe: bool
        /// People there may have work to offer.
        Hub: bool
    }

/// What opens a shut way (#567): a fact that code reads from the log.
[<RequireQualifiedAccess>]
type Until =
    /// This smaller event of this act has happened, both counted from 1.
    | Event of act: int * number: int
    /// This act's big event has happened.
    | Big of act: int
    /// A member of the party has this thing of the file.
    | Held of thing: string

/// Nobody gets through a way until the heroes stand at one end of it and `Until` is so (docs/design/shut-until.md).
type Shut =
    {
        /// What anybody sees there while it is shut.
        Seen: string
        /// What they see once `Until` is so and it is open.
        Open: string
        Until: Until
    }

/// A way that goes in both directions.
type Way =
    {
        From: string
        To: string
        /// What the way is called when one goes, and when one comes back.
        There: string
        Back: string
        /// None: open from the start.
        Shut: Shut option
    }

type Person =
    {
        Name: string
        Pronouns: Pronouns
        /// Secret: who they are to the story. The players never read it.
        Role: string
        Wants: string
        Home: string
        /// What anybody can see.
        Look: string
        Attitude: Attitude
        /// An SRD stat block's key; missing for a commoner.
        StatBlock: string option
        /// A beast or a monster, not a person.
        Creature: bool
    }

type Thing =
    {
        Name: string
        /// Secret: what it is to the story.
        Role: string
        /// What anybody can see.
        Look: string
        /// The place where it lies, or who has it.
        At: string
    }

/// Where the book opens: one of our lands by its key (Lands.openings), or a start of the file's own.
type Start =
    | Land of key: string
    | Own of Setup.OpeningSpec

type Campaign =
    {
        /// Letters, digits and hyphens.
        Id: string
        Name: string
        /// What the library says of it: the land, and nothing of the plot.
        Line: string
        /// A region file of the player's own, by its Id (#516): whoever lives there may be met. None: a world of our own.
        Region: string option
        Start: Start
        Throughline: string
        /// Secret: the real cause of what the heroes meet, in one to three sentences. Only the Resolver reads it, so that it
        /// makes up no other cause. Leave out the heart of the secret: it does not keep it (#515, the second try).
        Truth: string
        /// The question the story ends on.
        Ending: string
        /// What goes on as the book opens. Whoever lives at the start is there.
        Situation: string
        Acts: Act list
        Places: Place list
        Ways: Way list
        People: Person list
        Things: Thing list
    }

/// The most events an act may have before its big one.
let private mostEvents = 8

// The Resolver reads every place, person and thing from page 1, and the reviser the whole plan too, in a window of 12,288
// tokens: docs/design/campaign-file.md, "Size", has what a file at these limits comes to. The plan's own lines have the
// planner's limits (`missing`).
let private mostPlaces = 12
let private mostPeople = 14
let private mostThings = 8
let private mostWays = 16
let private mostNextDoor = 4
let private mostHeroes = 4
let private mostGear = 20
let private longestName = 40
let private longestLook = 160
let private longestWay = 80
let private longestStart = 400 // the start's description, and the Truth

let private eventsOf (campaign: Campaign) =
    campaign.Acts
    |> List.indexed
    |> List.collect (fun (index, act) ->
        [ for number, event in List.indexed act.Events do
              $"act {index + 1}, event {number + 1}", event
          $"act {index + 1}, the big event", act.Big ])

/// A name as an id has it, without its "the".
let private bareName (name: string) = (Slug.ofName name).Split '-' |> Array.except [ "the" ] |> String.concat "-"

/// The place where somebody or something of the file is found first.
let private siteOf (campaign: Campaign) (name: string) : string =
    let home (name: string) =
        campaign.People
        |> List.tryFind (fun person -> person.Name = name)
        |> Option.map _.Home
        |> Option.defaultValue name

    campaign.Things
    |> List.tryFind (fun thing -> thing.Name = name)
    |> Option.map (_.At >> home)
    |> Option.defaultValue (home name)

/// What the shut ways of the file (#567) would never let happen. It is played act by act from the start: each event that can
/// happen by then (its place, what it waits for and clues at two other places are in reach) and each thing that can be had
/// opens its ways, until nothing more does.
let private keptShut (spec: Setup.OpeningSpec) (campaign: Campaign) : string list =
    let site = siteOf campaign

    let rec reach (ways: Way list) (found: Set<string>) =
        let next =
            ways
            |> List.filter (fun way -> found.Contains way.From || found.Contains way.To)
            |> List.collect (fun way -> [ way.From; way.To ])
            |> Set.ofList
            |> Set.union found

        if next = found then found else reach ways next

    let start = Set.ofList (spec.StartName :: (spec.Nearby |> List.map _.Name))

    let isOpen (happened: Set<Until>) (way: Way) = way.Shut |> Option.forall (fun shut -> happened.Contains shut.Until)

    let inReach happened = reach (campaign.Ways |> List.filter (isOpen happened)) start

    let canHappen (places: Set<string>) (event: Moment) =
        let clues =
            event.Clues
            |> List.map (fun clue -> site clue.At)
            |> List.distinct
            |> List.filter (fun place -> place <> event.Place && places.Contains place)

        places.Contains event.Place
        && event.Waits |> List.forall (site >> places.Contains)
        && clues.Length >= 2

    /// All that has happened once nothing more can, before the act's big event.
    let rec settled (number: int) (act: Act) (happened: Set<Until>) =
        let places = inReach happened

        let next =
            [ for thing in campaign.Things do
                  if places.Contains(site thing.Name) then
                      Until.Held thing.Name
              for index, event in List.indexed act.Events do
                  if canHappen places event then
                      Until.Event(number, index + 1) ]
            |> Set.ofList
            |> Set.union happened

        if next = happened then happened else settled number act next

    if campaign.Ways |> List.forall _.Shut.IsNone then
        []
    else
        let problems, atEnd =
            campaign.Acts
            |> List.indexed
            |> List.mapFold
                (fun (happened, _) (index, act) ->
                    let number = index + 1
                    let happened = settled number act happened
                    let places = inReach happened

                    let problems =
                        [ for event, _ in List.indexed act.Events do
                              if not (happened.Contains(Until.Event(number, event + 1))) then
                                  $"act {number}, event {event + 1} cannot happen in its act: what it needs lies behind a way that is still shut"
                          if not (canHappen places act.Big) then
                              $"act {number}, the big event cannot happen: what it needs lies behind a way that is still shut" ]

                    // The act is over: every event of it opens what waits for it, happened or not.
                    let over =
                        Until.Big number :: (act.Events |> List.mapi (fun index _ -> Until.Event(number, index + 1)))

                    problems, (Set.union happened (Set.ofList over), happened))
                (Set.empty, Set.empty)

        [ yield! List.concat problems
          for way in campaign.Ways do
              if not (isOpen (snd atEnd) way) then
                  $"the way from {way.From} to {way.To} opens too late: only the story's last event is left by then" ]

/// What is wrong with the file as it stands, before a plan is made of it.
let private faults (spec: Setup.OpeningSpec) (campaign: Campaign) : string list =
    let start = spec.StartName
    let nextDoor = spec.Nearby |> List.map _.Name
    let places = start :: nextDoor @ (campaign.Places |> List.map _.Name)
    let people = campaign.People |> List.map _.Name
    let things = campaign.Things |> List.map _.Name
    let everything = places @ people @ things
    let events = eventsOf campaign

    /// `name`, asked for by `what`, is one of `among`.
    let known what (among: string list) kind name =
        [ if not (List.contains name among) then
              $"{what}: '{name}' is no {kind} of the file" ]

    /// `what` is written, on one line, and no longer than `limit`.
    let line = StoryArc.lineProblems

    let atMost (limit: int) what count =
        [ if count > limit then
              $"there are {count} {what}, more than {limit}" ]

    let short what limit (text: string) =
        [ if text.Length > limit then
              $"{what} is longer than {limit} characters" ]

    /// The first of each of `texts` that stand twice, by their `key`.
    let twice what (key: string -> string) (texts: string list) =
        texts
        |> List.groupBy key
        |> List.choose (fun (_, same) -> if same.Length > 1 then Some $"'{same.Head}' {what}" else None)

    /// The places that ways of the file, and the start's own, lead to.
    let rec reached (found: Set<string>) =
        let next =
            campaign.Ways
            |> List.collect (fun way ->
                [ if found.Contains way.From then
                      way.To
                  if found.Contains way.To then
                      way.From ])
            |> Set.ofList
            |> Set.union found

        if next = found then found else reached next

    let found = reached (Set.ofList (start :: nextDoor))

    [ if Slug.ofName campaign.Id <> campaign.Id || campaign.Id = "" then
          $"the Id '{campaign.Id}' is not letters, digits and hyphens"
      yield! StoryArc.lineProblems "the Name" 60 campaign.Name
      yield! StoryArc.lineProblems "the Line" 120 campaign.Line
      if spec.Brief.IsSome || not spec.Given.IsEmpty then
          "the start may have no Brief and no Given people"

      if spec.StartMinutes < 0 || spec.StartMinutes >= 24 * 60 then
          $"the start's hour is {spec.StartMinutes} minutes after midnight; it must be from 0 to {24 * 60 - 1}"

      for hero in spec.Party do
          if hero.GoldGp < 0 then
              $"{hero.Name} has {hero.GoldGp} gold"

          for item in hero.Gear do
              if item.Count < 1 then
                  $"{hero.Name} has {item.Count} of {item.Name}"

      if campaign.Acts.Length <> StoryArc.actCount then
          $"there are {campaign.Acts.Length} acts, not {StoryArc.actCount}"

      yield! atMost mostPlaces "Places" campaign.Places.Length
      yield! atMost mostPeople "People" campaign.People.Length
      yield! atMost mostThings "Things" campaign.Things.Length
      yield! atMost mostWays "Ways" campaign.Ways.Length
      yield! atMost mostNextDoor "places next door to the start" spec.Nearby.Length
      yield! atMost mostHeroes "heroes" spec.Party.Length

      for name in everything @ (spec.Party |> List.map _.Name) do
          yield! short $"the name '{name}'" longestName name

      yield! line "the Truth" longestStart campaign.Truth
      yield! line "the start's description" longestStart spec.StartDescription
      yield! line "the start's look" longestLook spec.StartVisual
      yield! line "the weather" longestLook spec.Weather

      for what, text in
          [ "Title", spec.Bible.Title
            "Genre", spec.Bible.Genre
            "Tone", spec.Bible.Tone
            "Magic", spec.Bible.Magic
            "Limits", spec.Bible.Limits
            "ArtStyle", spec.Bible.ArtStyle ] do
          yield! short $"the start's {what}" longestStart text

      for place in spec.Nearby do
          yield! line $"{place.Name}'s Description" StoryArc.maxLine place.Description
          yield! line $"{place.Name}'s Visual" longestLook place.Visual
          yield! line $"the way to {place.Name}" longestWay place.WayThere
          yield! line $"the way back from {place.Name}" longestWay place.WayBack

      for hero in spec.Party do
          for text in [ hero.Concept; hero.Visual; hero.Description ] do
              yield! short $"a line about {hero.Name}" StoryArc.maxLine text

          yield! atMost mostGear $"things that {hero.Name} carries" hero.Gear.Length

          for item in hero.Gear do
              yield! short $"the name '{item.Name}'" longestName item.Name

      // One name, one thing, a hero's too: the ids are made of them.
      yield! twice "names more than one thing" bareName ((spec.Party |> List.map _.Name) @ everything)

      // The notebook knows an event by its Lead and a danger by its Name.
      yield! twice "is the Lead of more than one event" Slug.ofName (events |> List.map (fun (_, event) -> event.Lead))
      yield!
          twice "is what happens at more than one event" Slug.ofName (events |> List.map (fun (_, event) -> event.What))
      yield! twice "is the danger of more than one act" Slug.ofName (campaign.Acts |> List.map _.Danger.Name)

      yield!
          twice
              "is written as a clue more than once"
              Slug.ofName
              (events |> List.collect (fun (_, event) -> event.Clues |> List.map _.Text))

      // The start has its ways to what is next door already.
      for (one, other), ways in
          (nextDoor |> List.map (fun name -> start, name))
          @ (campaign.Ways |> List.map (fun way -> way.From, way.To))
          |> List.countBy (fun (one, other) -> min one other, max one other) do
          if ways > 1 then
              $"more than one way joins {one} and {other}"

      for place in campaign.Places do
          yield! line $"{place.Name}'s Description" StoryArc.maxLine place.Description
          yield! line $"{place.Name}'s Visual" longestLook place.Visual

          if not (found.Contains place.Name) then
              $"no way leads to {place.Name}"

      // The map shows a place next door by its name before any page does (#536).
      // And a way is told by its place's name (#469), but not when that gives away somebody unmet.
      for place in places do
          for name in people @ things do
              if PlayersView.mayTell (EntityRef.Character(CharacterId ""), name) place then
                  $"the name of {place} tells of {name}"

      for way in campaign.Ways do
          yield! known "a way" places "place" way.From
          yield! known "a way" places "place" way.To

          if way.From = way.To then
              $"a way leads from {way.From} to itself"

          yield! line $"the way from {way.From} to {way.To}" longestWay way.There
          yield! line $"the way back from {way.To} to {way.From}" longestWay way.Back

          match way.Shut with
          | None -> ()
          | Some shut ->
              let what = $"the shut way from {way.From} to {way.To}"

              if way.From = start || way.To = start then
                  $"{what} is at the start: what is seen there is told as the heroes come to it, and the story begins there"

              for said, text in [ "Seen", shut.Seen; "Open", shut.Open ] do
                  yield! line $"{what}: its {said}" longestLook text

                  for name in people @ things do
                      if PlayersView.mayTell (EntityRef.Character(CharacterId ""), name) text then
                          $"{what}: its {said} tells of {name}"

              match shut.Until with
              | Until.Held thing -> yield! known what things "thing" thing
              | Until.Big number ->
                  if number < 1 || number > campaign.Acts.Length then
                      $"{what} waits for act {number}, and there is none"
              | Until.Event(number, event) ->
                  if
                      number < 1
                      || number > campaign.Acts.Length
                      || event < 1
                      || event > campaign.Acts[number - 1].Events.Length
                  then
                      $"{what} waits for act {number}, event {event}, and there is none"

      for person in campaign.People do
          yield! known $"{person.Name}'s Home" places "place" person.Home
          yield! line $"{person.Name}'s Look" longestLook person.Look

          match person.StatBlock with
          | Some key when (Srd.tryStatBlock key).IsNone -> $"{person.Name}: there is no stat block '{key}'"
          | _ -> ()

      for thing in campaign.Things do
          yield! known $"{thing.Name}'s At" (places @ people) "place or person" thing.At
          yield! line $"{thing.Name}'s Look" longestLook thing.Look

      for number, act in List.indexed campaign.Acts do
          if act.Events.Length < 1 || act.Events.Length > mostEvents then
              $"act {number + 1} has {act.Events.Length} events before its big one, not 1 to {mostEvents}"

          if act.Danger.Owner <> StoryArc.nobody then
              yield! known $"act {number + 1}'s danger" people "person" act.Danger.Owner

      for what, event in events do
          yield! known what places "place" event.Place

          if not (event.Lead.Contains(event.Place, System.StringComparison.OrdinalIgnoreCase)) then
              $"{what}: its Lead does not name {event.Place}"

          for name in event.Needs do
              yield! known what (people @ things) "person or thing" name

              if List.contains name (people @ things) && siteOf campaign name <> event.Place then
                  $"{what}: {name} is not at {event.Place}; say so in Waits if the heroes must bring them"

          for name in event.Waits do
              yield! known what (people @ things) "person or thing" name

              if List.contains name (people @ things) && siteOf campaign name = event.Place then
                  $"{what}: {name} is at {event.Place} already, so it cannot wait for them"

              // A Lead may be all that the heroes hear: once they have it, no clue of this event is given any more.
              if not (event.Lead.Contains(name, System.StringComparison.OrdinalIgnoreCase)) then
                  $"{what}: it waits for {name}, and its Lead does not name them"

              // Nothing happens there without them, so the heroes must have two ways to learn of them.
              let told =
                  event.Clues
                  |> List.filter (fun clue -> clue.Text.Contains(name, System.StringComparison.OrdinalIgnoreCase))
                  |> List.map (fun clue -> siteOf campaign clue.At)
                  |> List.distinct

              if told.Length < 2 then
                  $"{what}: it waits for {name}, and its clues name them at fewer than two places"

          if event.Clues.Length <> StoryArc.routes then
              $"{what} has {event.Clues.Length} clues, not {StoryArc.routes}"

          for clue in event.Clues do
              yield! known $"{what}, a clue" everything "place, person or thing" clue.At

          // A clue at the event's own place leads nobody there, and one elsewhere may be missed.
          let elsewhere =
              event.Clues
              |> List.map (fun clue -> siteOf campaign clue.At)
              |> List.distinct
              |> List.except [ event.Place ]

          if elsewhere.Length < 2 then
              $"{what}: its clues lie at fewer than two other places" ]

/// The file's plan as the planner's drafts, and then as its arc, by the rules of every plan.
let private planned (world: World) (campaign: Campaign) : Result<Event list, string list> =
    let placeCast name about safe hub : ArcDraft.Cast =
        { Name = name
          Role = about
          Kind = ArcDraft.Place
          Wants = ""
          Safety = if safe then ArcDraft.Safe else ArcDraft.Dangerous
          Hub = if hub then ArcDraft.Hub else ArcDraft.NotHub
          Pronouns = None }

    let cast: ArcDraft.Cast list =
        [ for place in campaign.Places do
              placeCast place.Name place.Description place.Safe place.Hub
          for person in campaign.People do
              { Name = person.Name
                Role = person.Role
                Kind = if person.Creature then ArcDraft.Creature else ArcDraft.Person
                Wants = person.Wants
                Safety = ArcDraft.Dangerous
                Hub = ArcDraft.NotHub
                Pronouns = Some person.Pronouns }
          for thing in campaign.Things do
              { Name = thing.Name
                Role = thing.Role
                Kind = ArcDraft.Thing
                Wants = ""
                Safety = ArcDraft.Dangerous
                Hub = ArcDraft.NotHub
                Pronouns = None } ]

    let needs (event: Moment) = event.Place :: event.Needs @ event.Waits

    let spine: ArcDraft.Spine =
        { Throughline = campaign.Throughline
          Ending = campaign.Ending
          Cast =
            // What is next door to the start is in the world, and its safety is asked as in every story.
            [ for place in world.Locations.Values do
                  if place.Id <> world.PartyLocation then
                      placeCast place.Name place.Description false false ]
            @ cast
          Opening =
            { Situation = campaign.Situation
              Present =
                campaign.People
                |> List.filter (fun person -> person.Home = world.Locations[world.PartyLocation].Name)
                |> List.map _.Name }
          Acts =
            campaign.Acts
            |> List.map (fun act ->
                { Question = act.Question
                  Front =
                    { Name = act.Danger.Name
                      Owner = act.Danger.Owner
                      Wants = act.Danger.Wants
                      Steps = act.Danger.Steps
                      Pace = ClockPace.Steady }
                  TurningPoint =
                    { What = act.Big.What
                      Lead = act.Big.Lead
                      Needs = needs act.Big } }) }

    let detailed (arc: Arc) (number: int, act: Act) =
        StoryArc.ofDetailOf
            (fun _ -> StoryArc.maxWhat)
            act.Events.Length
            world
            0
            number
            arc
            { Cast = []
              Beats =
                act.Events
                |> List.map (fun event ->
                    { What = event.What
                      Lead = event.Lead
                      Needs = needs event }) }
        |> Result.bind (fun (beats, added) ->
            let beats = beats @ (StoryArc.turnOf number arc |> Option.toList)

            let routes: ArcDraft.Routes =
                { Beats =
                    List.zip beats (act.Events @ [ act.Big ])
                    |> List.map (fun (beat, event) ->
                        { Beat = StoryArc.beatKey beat.Key
                          Routes = event.Clues |> List.map (fun clue -> { Text = clue.Text; Via = clue.At }) }) }

            StoryArc.withRoutes arc.Cast beats routes
            |> Result.map (fun routed ->
                let waiting =
                    List.zip routed (act.Events @ [ act.Big ])
                    |> List.map (fun (beat, event) ->
                        match event.Waits with
                        | [] -> beat
                        | names ->
                            { beat with
                                Waits = Some(names |> List.choose (StoryArc.keyOfName arc.Cast)) })

                ActDetailed(number, waiting, added)))
        |> Result.mapError (List.map (fun problem -> $"act {number}: {problem}"))

    match StoryArc.ofSpine world world.PartyLocation 0 spine with
    | Error problems -> Error problems
    | Ok arc ->
        let arc =
            { arc with
                Truth = Some campaign.Truth
                Acts =
                    List.map2
                        (fun (planned: RPGGen.Core.Act) (act: Act) ->
                            { planned with
                                Before = Some(StoryArc.beforeTurn act.Events.Length) })
                        arc.Acts
                        campaign.Acts }

        let acts = campaign.Acts |> List.indexed |> List.map (fun (index, act) -> detailed arc (index + 1, act))

        match
            acts
            |> List.collect (function
                | Error problems -> problems
                | Ok _ -> [])
        with
        | [] -> Ok(ArcDrafted arc :: (acts |> List.choose Result.toOption))
        | problems -> Error problems

/// Everything of the file that its plan does not hold word for word: the planner's rules cut and drop without a word.
let missing (campaign: Campaign) (arc: Arc) : string list =
    let names = arc.Cast |> List.map (fun entry -> entry.Key, entry.Name) |> Map.ofList
    let namesOf keys = keys |> List.map (fun key -> names[key]) |> Set.ofList

    let held what (written: 'part) (kept: 'part) =
        [ if written <> kept then
              $"{what} does not come through whole: is a line too long, or has it a line break or spare spaces?" ]

    [ yield! held "the Throughline" campaign.Throughline arc.Throughline
      yield! held "the Ending" campaign.Ending arc.Ending
      yield! held "the Situation" campaign.Situation arc.Opening.Situation
      for person in campaign.People do
          let kept = arc.Cast |> List.tryFind (fun entry -> entry.Name = person.Name)
          yield! held person.Name (Some person.Role) (kept |> Option.map _.Role)

          yield!
              held
                  $"what {person.Name} wants"
                  (if person.Wants = "" then None else Some person.Wants)
                  (kept |> Option.bind _.Wants)
      for thing in campaign.Things do
          yield!
              held
                  thing.Name
                  (Some thing.Role)
                  (arc.Cast |> List.tryFind (fun entry -> entry.Name = thing.Name) |> Option.map _.Role)
      for number, act in List.indexed campaign.Acts do
          let kept = arc.Acts[number]
          yield! held $"act {number + 1}'s question" act.Question kept.Question

          yield!
              held
                  $"act {number + 1}'s danger"
                  (act.Danger.Name, act.Danger.Wants, act.Danger.Steps)
                  (kept.Front.Name, kept.Front.Wants, kept.Front.Steps)

          let beats = StoryArc.beatsOf (number + 1) arc |> List.sortBy _.Turn

          for event, beat in List.zip (act.Events @ [ act.Big ]) beats do
              yield!
                  held
                      $"act {number + 1}, '{event.What}'"
                      (event.What,
                       event.Lead,
                       Set.ofList (event.Place :: event.Needs @ event.Waits),
                       Set.ofList event.Waits,
                       event.Clues |> List.map (fun clue -> clue.Text, Some clue.At))
                      (beat.What,
                       beat.Lead,
                       namesOf beat.Needs,
                       beat.Waits |> Option.defaultValue [] |> namesOf,
                       beat.Routes
                       |> List.map (fun route -> route.Text, route.Via |> Option.map (fun key -> names[key]))) ]

/// The places, ways, people and things of the file, each where it belongs, and tied to the plan. After `ArcDrafted` on page
/// 0, so the players know none of it until a page names it (PlayersView.arcMadeOn).
let private made (planned: World) (campaign: Campaign) : Event list =
    let placeNamed (world: World) name = (world.Locations.Values |> Seq.find (fun place -> place.Name = name)).Id

    let add (world: World, events: Event list) (create: World -> Event list) =
        let created = create world
        Evolve.fold world created, events @ created

    let slug (world: World) name = Slug.unique (World.idTaken world) (Slug.ofName name)

    let peopled, people =
        [ for place in campaign.Places do
              fun world ->
                  [ LocationCreated
                        { Id = LocationId(slug world place.Name)
                          Name = place.Name
                          Description = place.Description
                          Visual = place.Visual
                          Exits = []
                          Tags = Set.empty } ]
          for way in campaign.Ways do
              fun world ->
                  let one, other = placeNamed world way.From, placeNamed world way.To

                  [ ExitAdded(
                        one,
                        { To = other
                          Label = way.There
                          Tags = Set.empty }
                    )
                    ExitAdded(
                        other,
                        { To = one
                          Label = way.Back
                          Tags = Set.empty }
                    ) ]
          for person in campaign.People do
              fun world ->
                  let home = placeNamed world person.Home

                  Decide.newNpc
                      world
                      { Name = person.Name
                        Pronouns = Some person.Pronouns
                        Concept = person.Role
                        Visual = person.Look
                        Description = person.Look
                        StatBlock = person.StatBlock
                        Attitude = person.Attitude
                        Place = Place(Id.location home)
                        Carrying = [] }
                      home
                      (CharacterId(slug world person.Name)) ]
        |> List.fold add (planned, [])

    let world, things =
        [ for thing in campaign.Things do
              fun world ->
                  let holder =
                      world.Characters.Values
                      |> Seq.tryFind (fun person -> person.Name = thing.At)
                      |> Option.map (_.Id >> HeldBy)
                      |> Option.defaultWith (fun () -> InLocation(placeNamed world thing.At))

                  [ ItemCreated
                        { Id = ItemId(slug world thing.Name)
                          Name = thing.Name
                          Kind = Gear
                          Description = thing.Look
                          Holder = holder
                          Quantity = 1
                          Tags = Set.empty } ] ]
        |> List.fold add (peopled, [])

    // Last, so that what opens each is made already.
    let shut =
        let happened (number: int) (isIt: int -> Beat -> bool) =
            StoryArc.beatsOf number planned.Arc.Value
            |> List.sortBy _.Turn
            |> List.indexed
            |> List.find (fun (index, beat) -> isIt index beat)
            |> fun (_, beat) -> Opener.Happened beat.Key

        campaign.Ways
        |> List.choose (fun way ->
            way.Shut
            |> Option.map (fun shut ->
                WayShut
                    { One = placeNamed world way.From
                      Other = placeNamed world way.To
                      Seen = shut.Seen
                      Open = shut.Open
                      Until =
                        match shut.Until with
                        | Until.Event(act, number) -> happened act (fun index _ -> index = number - 1)
                        | Until.Big act -> happened act (fun _ beat -> beat.Turn)
                        | Until.Held thing ->
                            Opener.Held((world.Items.Values |> Seq.find (fun item -> item.Name = thing)).Id) }))

    // Not what people carry by their stat block: a guard's Mace is not the file's.
    let named = people |> List.filter (fun event -> not event.IsItemCreated)
    people @ things @ StoryArc.bind world 0 (named @ things) @ shut

/// The names of the plan that are tied to nothing the file made: a second person would be made for each in play.
let private loose (before: World) (after: World) : string list =
    let start = before.Locations.Values |> Seq.map _.Name |> Set.ofSeq

    let there =
        function
        | EntityRef.Character id -> before.Characters.ContainsKey id
        | EntityRef.Item id -> before.Items.ContainsKey id
        | _ -> false

    [ for entry in after.Arc.Value.Cast do
          match entry.Bound with
          | Some(entity, _) when start.Contains entry.Name || not (there entity) -> ()
          | _ -> $"{entry.Name} is not tied to anybody or anything of the file" ]

/// The start and its heroes, then the whole plan, then its places and people.
let private begun (spec: Setup.OpeningSpec) (campaign: Campaign) : Result<Event list, string list> =
    Setup.opening spec
    |> Result.bind (fun setup ->
        let world = Evolve.fold Evolve.empty setup

        planned world campaign
        |> Result.bind (fun plan ->
            let world = Evolve.fold world plan

            match missing campaign world.Arc.Value with
            | [] ->
                let made = made world campaign

                let whole = Evolve.fold world made

                match loose world whole @ Invariants.check Evolve.empty whole with
                | [] -> Ok(setup @ plan @ made)
                | problems -> Error problems
            | problems -> Error problems))

/// Page 0's events before a word is written, or every reason why the file is refused. `spec`: the start that the file names.
let opening (spec: Setup.OpeningSpec) (campaign: Campaign) : Result<Event list, string list> =
    match faults spec campaign with
    | [] ->
        match keptShut spec campaign with
        | [] -> begun spec campaign
        | problems -> Error problems
    | problems -> Error problems

/// Page 0's events with these heroes in place of the file's own (#577). A name too like one of the file's is refused, for a
/// page could mean either; the player reads why, so the reason does not say who or what has it.
let openingWith
    (heroes: Setup.PcSpec list)
    (spec: Setup.OpeningSpec)
    (campaign: Campaign)
    : Result<Event list, string list> =
    let people = campaign.People |> List.map _.Name

    let everything =
        spec.StartName :: (spec.Nearby |> List.map _.Name)
        @ (campaign.Places |> List.map _.Name)
        @ people
        @ (campaign.Things |> List.map _.Name)

    let owned = people |> List.map PlayersView.ownNames |> Set.unionMany

    /// The same name, or a first or last name shared with a person.
    let taken (hero: string) =
        everything |> List.exists (fun name -> bareName name = bareName hero)
        || not (Set.intersect owned (PlayersView.ownNames hero)).IsEmpty

    match heroes |> List.map _.Name |> List.filter taken with
    | [] -> begun { spec with Party = heroes } campaign
    | names ->
        names
        |> List.map (fun name -> $"another name for {name}: this tale has one too like it already")
        |> Error
