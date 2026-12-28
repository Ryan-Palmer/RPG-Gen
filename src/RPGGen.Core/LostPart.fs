/// The dead one's part goes to somebody else (#486, docs/design/lost-part.md): who or what could show an event that a death
/// took, and code's checks of the new words. The model chooses from the list and writes two lines; nobody new is made.
module RPGGen.Core.LostPart

open System
open System.Text.RegularExpressions

/// Where the new event waits: a place of the world, or the plan's own place for the old event, made or not.
type Site =
    | Stands of LocationId
    | Planned of CastKey

/// Somebody or something that could show the event, or its place alone (`Kind` CastPlace).
type Carrier =
    {
        Name: string
        Kind: CastKind
        /// In the world already.
        Entity: EntityRef option
        /// In the plan's cast already.
        Entry: CastKey option
        /// What the DM knows of them: for the choice alone, never for the writer.
        Known: string
        /// What the players may know of them, for somebody or something in the world.
        Look: string
        Pronouns: Pronouns option
        Site: Site
    }

/// The event written anew. What before Lead: the lead points to it.
type Draft = { What: string; Lead: string }

/// The name of the place where the event would wait for this one.
let siteName (world: World) (carrier: Carrier) : string =
    match carrier.Site with
    | Stands id -> World.placeName world id
    | Planned key -> world.Arc |> Option.bind (StoryArc.tryCast key) |> Option.map _.Name |> Option.defaultValue ""

/// The most on the list: as many as there are answer words.
let most = 6

/// The role of somebody whom the players met and the plan did not have: code knows no secret about them.
let metRole = "met on the way"

/// The dead or destroyed one that a lost event needed.
let goneOf (world: World) (beat: Beat) : (EntityRef * CastEntry) option =
    world.Arc
    |> Option.bind (fun arc ->
        beat.Needs
        |> List.choose (fun key -> StoryArc.tryCast key arc)
        |> List.tryFind (StoryArc.gone world)
        |> Option.bind (fun entry -> StoryArc.entityOf entry |> Option.map (fun entity -> entity, entry)))

/// The lost event of the act in play to ask about after the last of `pages`: one for each death, asked once. The turning
/// point if that was lost, else the first in the plan's order.
let wanted (pages: Page list) : (Beat * EntityRef * CastEntry) option =
    let world = Evolve.ofPages pages

    match world.Arc, List.tryLast pages with
    | Some arc, Some last when
        arc.Closed.IsNone
        && last.Number > 0
        && last.Round.IsNone
        && world.Combat.IsNone
        && not (StoryArc.closing world)
        ->
        let asked =
            pages
            |> List.collect Evolve.pageEvents
            |> List.choose (function
                | PartMoved(_, gone, _, _, _) -> Some gone
                | _ -> None)
            |> Set.ofList

        StoryArc.current arc
        |> Option.map (fun act -> StoryArc.beatsOf act.Number arc)
        |> Option.defaultValue []
        |> List.filter _.Lost.IsSome
        |> List.choose (fun beat -> goneOf world beat |> Option.map (fun (gone, entry) -> beat, gone, entry))
        |> List.filter (fun (_, gone, _) -> not (asked.Contains gone))
        |> List.sortBy (fun (beat, _, _) -> not beat.Turn)
        |> List.tryHead
    | _ -> None

let private placeOfItem (world: World) (item: Item) =
    match World.keeperOf world item with
    | Some who -> World.tryCharacter who world |> Option.map _.Location
    | None ->
        match item.Holder with
        | InLocation place -> Some place
        | HeldBy _
        | InContainer _ -> None

/// Who or what could show the event instead, the likeliest kinds first (section 3). Never the dead, the destroyed, an enemy, a
/// runaway, the party or what it carries, nor whoever is behind the act; and only with a place to wait at.
let carriers (pages: Page list) (beat: Beat) : Carrier list =
    let world = Evolve.ofPages pages

    match world.Arc with
    | None -> []
    | Some arc ->
        let seen = PlayersView.seen pages "" world
        let inParty id = List.contains id world.Party
        let owner = StoryArc.current arc |> Option.bind _.Front.Owner
        let entryOf entity = arc.Cast |> List.tryFind (fun entry -> StoryArc.entityOf entry = Some entity)

        let behind = owner |> Option.bind (fun key -> StoryArc.tryCast key arc) |> Option.bind StoryArc.entityOf

        let dead =
            beat.Needs
            |> List.choose (fun key -> StoryArc.tryCast key arc)
            |> List.filter (StoryArc.gone world)
            |> List.choose StoryArc.entityOf

        let whole (item: Item) = not (item.Tags.Contains "destroyed") && not (item.Tags.Contains "hidden")

        let site place = if World.isRoadside world place then None else Some(Stands place)

        let ofItem (item: Item) =
            placeOfItem world item
            |> Option.bind site
            |> Option.map (fun site ->
                let entry = entryOf (Item item.Id)

                { Name = item.Name
                  Kind = CastThing
                  Entity = Some(Item item.Id)
                  Entry = entry |> Option.map _.Key
                  Known = entry |> Option.map _.Role |> Option.defaultValue item.Description
                  // One that the plan made and no page has shown is still a secret.
                  Look = if PlayersView.showsItem seen item.Id then item.Description else ""
                  Pronouns = None
                  Site = site })

        let held (item: Item) =
            match item.Holder with
            | HeldBy who -> List.contains (Character who) dead
            | _ -> false

        let left =
            world.Items.Values
            |> Seq.filter (fun item -> held item && whole item && not item.Kind.IsWeapon && not item.Kind.IsArmor)
            |> Seq.choose ofItem
            |> Seq.truncate 1
            |> Seq.toList

        let met =
            world.Characters.Values
            |> Seq.filter (fun who ->
                who.Kind = NonPlayer
                && who.Life <> Dead
                && who.Attitude <> Hostile
                && not (who.Tags.Contains "fled")
                && not (inParty who.Id)
                && Some(Character who.Id) <> behind
                && PlayersView.showsCharacter seen who.Id)
            // Those of the plan first, then whoever is where the event was to be or where the party is.
            |> Seq.sortBy (fun who ->
                (entryOf (Character who.Id)).IsNone,
                Some who.Location <> StoryArc.placeOf arc beat && who.Location <> world.PartyLocation)
            |> Seq.choose (fun who ->
                site who.Location
                |> Option.map (fun site ->
                    let entry = entryOf (Character who.Id)

                    { Name = who.Name
                      Kind = entry |> Option.map _.Kind |> Option.defaultValue CastPerson
                      Entity = Some(Character who.Id)
                      Entry = entry |> Option.map _.Key
                      Known =
                        entry
                        |> Option.map _.Role
                        |> Option.defaultValue (if who.Concept = "" then who.Description else who.Concept)
                      Look = StoryArc.withoutRole world who.Name who.Description
                      Pronouns = World.pronounsOf world (Character who.Id)
                      Site = site }))
            |> Seq.truncate 2
            |> Seq.toList

        let things =
            arc.Cast
            |> List.choose (fun entry ->
                match StoryArc.entityOf entry with
                | Some(Item id) -> world.Items.TryFind id
                | _ -> None)
            |> List.filter (fun item ->
                // It lies somewhere: nobody has it.
                whole item && (World.keeperOf world item).IsNone)
            |> List.choose ofItem
            |> List.truncate 1

        let plannedPlace = StoryArc.placeNeed arc.Cast beat

        let ofEntry (site: CastEntry) (entry: CastEntry) =
            { Name = entry.Name
              Kind = entry.Kind
              Entity = StoryArc.entityOf entry
              Entry = Some entry.Key
              Known = entry.Role
              Look = ""
              Pronouns = entry.Pronouns
              Site = Planned site.Key }

        let place = plannedPlace |> Option.map (fun entry -> ofEntry entry entry) |> Option.toList

        let room = most - left.Length - met.Length - things.Length - place.Length

        let unmet =
            match plannedPlace with
            | Some site ->
                arc.Cast
                |> List.filter (fun entry ->
                    entry.Bound.IsNone && StoryArc.canAct entry.Kind && Some entry.Key <> owner)
                |> List.truncate room
                |> List.map (ofEntry site)
            | None -> []

        left @ met @ things @ place @ unmet

/// The one chosen: the most odds over both orders, if it beats NONE in each. `answers`: for each order, every carrier's odds
/// and NONE's; a failed order chooses nobody, and nor does one whose answer words hold less than half of the odds.
let chosen (answers: ((Carrier * float) list * float) option list) : Carrier option =
    let answered (odds: (Carrier * float) list, none) = List.sumBy snd odds + none >= 0.5

    match answers |> List.choose (Option.filter answered) with
    | [] -> None
    | read when read.Length < answers.Length -> None
    | read ->
        let best, _ =
            read
            |> List.collect fst
            |> List.groupBy fst
            |> List.map (fun (carrier, odds) -> carrier, odds |> List.sumBy snd)
            |> function
                | [] -> None, 0.0
                | sums -> sums |> List.maxBy snd |> fun (carrier, sum) -> Some carrier, sum

        best
        |> Option.filter (fun best ->
            read
            |> List.forall (fun (odds, none) ->
                odds |> List.exists (fun (carrier, odd) -> carrier = best && odd > none)))

// ---------- The words ----------

/// Everything that only the DM knows and that the new event must not say: the plan but for what has happened, the unearned
/// secrets and the truth of each job.
let hidden (world: World) (beat: Beat) : string list =
    [ match world.Arc with
      | None -> ()
      | Some arc ->
          yield arc.Throughline
          yield arc.Ending

          for entry in arc.Cast do
              yield entry.Role
              yield! Option.toList entry.Wants

          for act in arc.Acts do
              yield act.Question
              yield act.Front.Wants
              yield! act.Front.Steps

          for other in arc.Beats do
              if other.Key <> beat.Key && other.Reached.IsNone then
                  yield other.What
                  yield other.Lead

      for secret in world.Notebook.Secrets do
          if not (Notebook.earned secret) then
              yield secret.Truth

      for side in world.Sides do
          for other in side.Beats do
              if other.Reached.IsNone then
                  yield other.What
                  yield other.Lead

          for entry in side.Cast do
              yield entry.Role

      for hook in world.Hooks do
          match hook.Place with
          | Some place ->
              yield place.Really
              yield place.Shown
              yield! place.Wants |> List.map snd
          | None -> () ]
    |> List.filter (StoryArc.nameWords >> List.isEmpty >> not)

/// Which of `secrets` a text gives away in words that none of `known` has.
let givesAway (world: World) (secrets: string list) (known: string list) (text: string) : string list =
    let runs = Copies.runs world
    let ofKnown = known |> List.map runs |> Set.unionMany
    let ofText = runs text

    secrets
    |> List.filter (fun secret ->
        let ofSecret = runs secret

        if ofSecret.IsEmpty then
            let gives = Copies.givesAway world secret
            gives text && not (List.exists gives known)
        else
            not (Set.intersect ofSecret ofText - ofKnown).IsEmpty)

/// A place's look, when the players know the place.
let placeLook (pages: Page list) (place: LocationId) : string =
    let world = Evolve.ofPages pages

    if (PlayersView.seen pages "" world).Unknown.Contains place then
        ""
    else
        world.Locations.TryFind place |> Option.map _.Description |> Option.defaultValue ""

let private fillers = set [ "the"; "a"; "an"; "of" ]

/// The words of a name that are somebody's own: capitals, and no kind, role or look.
let private ownWords (name: string) =
    Regex.Matches(name, @"\p{Lu}[\p{L}'’-]*\p{L}")
    |> Seq.map _.Value
    |> Seq.filter (fun word ->
        let lower = word.ToLowerInvariant()
        not (fillers.Contains lower) && not (Names.isGeneric lower))
    |> Seq.toList

/// A text names somebody: by the whole name, or by a word of it that is their own.
let names (name: string) (text: string) =
    let whole = StoryArc.nameWords name |> List.filter (fillers.Contains >> not) |> String.concat " "

    (whole <> "" && StoryArc.repeats whole text)
    || ownWords name
       |> List.exists (fun word -> Regex.IsMatch(text, $@"(?<![\p{{L}}]){Regex.Escape word}(?![\p{{L}}])"))

/// A thing is also named by its last word ("the ledger").
let private namesCarrier (carrier: Carrier) (text: string) =
    names carrier.Name text
    || (carrier.Kind = CastThing
        && StoryArc.nameWords carrier.Name
           |> List.tryLast
           |> Option.exists (fun word -> StoryArc.repeats word text))

/// The words that the writer was shown, which are no secret: the old event, the pages and the public looks.
let shown (pages: Page list) (beat: Beat) (carrier: Carrier) : string list =
    [ yield beat.What
      yield beat.Lead
      yield carrier.Look
      match carrier.Site with
      | Stands place -> yield placeLook pages place
      | Planned _ -> ()
      yield! pages |> List.map _.Narration ]

/// What is wrong with the new words, one line each, for the second try.
let problems (pages: Page list) (beat: Beat) (carrier: Carrier) (draft: Draft) : string list =
    let world = Evolve.ofPages pages
    let both = $"{draft.What} {draft.Lead}"

    let living =
        [ for who in world.Characters.Values do
              if who.Kind = NonPlayer && who.Life <> Dead then
                  who.Name
          match world.Arc with
          | Some arc ->
              for entry in arc.Cast do
                  if StoryArc.canAct entry.Kind && not (StoryArc.gone world entry) then
                      entry.Name
          | None -> () ]

    [ yield! StoryArc.lineProblems "What" StoryArc.maxLine draft.What
      yield! StoryArc.beatLength "What" draft.What
      yield! StoryArc.lineProblems "Lead" StoryArc.maxLine draft.Lead

      for id in world.Party do
          match World.tryCharacter id world with
          | Some hero when names hero.Name both -> yield $"it names {hero.Name}, one of the party"
          | _ -> ()

      if carrier.Kind = CastPlace then
          match living |> List.tryFind (fun name -> names name draft.What) with
          | Some name -> yield $"it has {name} in it: nobody alive shows it, only what is there"
          | None -> ()
      elif not (namesCarrier carrier draft.What) then
          yield $"What does not name {carrier.Name}"

      if StoryArc.nameWords draft.What = StoryArc.nameWords beat.What then
          yield "What is the old event again"

      if not (givesAway world (hidden world beat) (shown pages beat carrier) both).IsEmpty then
          yield "it tells something else of the plan: say only what the old event says" ]

// ---------- The new event ----------

/// The new event and the cast entries it needs. It waits at a place, so it has no routes (#469); it is the act's turning point
/// when no other can be.
let made (world: World) (page: int) (beat: Beat) (carrier: Carrier) (draft: Draft) : (Beat * CastEntry list) option =
    world.Arc
    |> Option.map (fun arc ->
        let entryFor (cast: CastEntry list) (entity: EntityRef) (kind: CastKind) (name: string) =
            match cast |> List.tryFind (fun entry -> StoryArc.entityOf entry = Some entity) with
            | Some entry -> entry.Key, []
            | None ->
                let entry =
                    { Key = Seq.head (StoryArc.castKeys "k" cast)
                      Kind = kind
                      Name = name
                      Role = metRole
                      Wants = None
                      Bound = Some(entity, page)
                      Safe = false
                      Hub = None
                      Pronouns = World.pronounsOf world entity }

                entry.Key, [ entry ]

        let own, added =
            match carrier.Kind, carrier.Entry, carrier.Entity with
            | CastPlace, _, _ -> [], []
            | _, Some key, _ -> [ key ], []
            | kind, None, Some entity ->
                let key, added = entryFor arc.Cast entity kind carrier.Name
                [ key ], added
            | _ -> [], []

        let place, placeAdded =
            match carrier.Site with
            | Planned key -> key, []
            | Stands id ->
                let name = world.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)

                entryFor (arc.Cast @ added) (Location id) CastPlace name

        let cast = added @ placeAdded

        let turnWaits =
            StoryArc.beatsOf beat.Act arc |> List.exists (fun other -> other.Turn && StoryArc.waiting other)

        // Whole, not `with`: nothing else of the dead one's event may come along unseen.
        { Key = Seq.head (StoryArc.beatKeys beat.Act arc)
          Act = beat.Act
          What = StoryArc.unkey world (arc.Cast @ cast) (Notebook.tidy draft.What)
          Lead = StoryArc.unkey world (arc.Cast @ cast) (Notebook.tidy draft.Lead)
          Turn = not turnWaits
          Needs = own @ [ place ]
          Routes = []
          Opened = None
          Pushed = None
          Reached = None
          Lost = None },
        cast)
