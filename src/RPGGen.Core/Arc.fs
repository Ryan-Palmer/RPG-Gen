namespace RPGGen.Core

open System
open System.Text.RegularExpressions

/// The arc writer's drafts (#211, docs/design/story-arc.md §6): the words of the arc, written by the model. Code
/// gives every key, checks every link and count, and makes the arc of the drafts that pass (StoryArc.ofSpine,
/// StoryArc.ofDetail, StoryArc.withRoutes). Names link the parts of one draft; code turns them into keys.
[<RequireQualifiedAccess>]
module ArcDraft =
    type Kind =
        | Person
        | Creature
        | Place
        | Thing

    /// A place's pacing (§7): safe places add no pressure.
    type Safety =
        | Safe
        | Dangerous

    /// Whether a place has work on offer (#272): a village, an inn, a market.
    type Hub =
        | Hub
        | NotHub

    /// Role before Kind: the choice follows what was just written (#258).
    type Cast =
        {
            Name: string
            Role: string
            Kind: Kind
            /// A person's or a creature's aim; "" for none.
            Wants: string
            /// Places only; ignored for the rest.
            Safety: Safety
            /// Places only; ignored for the rest.
            Hub: Hub
            /// A person's or a creature's; ignored for the rest. None only for someone from a brief older than #311.
            Pronouns: Pronouns option
        }

    type Front =
        {
            Name: string
            /// A cast name, or "nobody".
            Owner: string
            Wants: string
            Steps: string list
            Pace: ClockPace
        }

    type TurningPoint =
        {
            What: string
            Lead: string
            /// Cast names.
            Needs: string list
        }

    type Act =
        { Question: string
          Front: Front
          TurningPoint: TurningPoint }

    /// One event's sentence, written again.
    type Reworded = { What: string }

    type Opening =
        {
            Situation: string
            /// Cast names of the people there as the book opens.
            Present: string list
        }

    /// Call 1: the whole story's shape.
    type Spine =
        { Throughline: string
          Ending: string
          Cast: Cast list
          Opening: Opening
          Acts: Act list }

    /// Where a sequel's story may start (#223), and the places offered.
    type NewPlace =
        {
            Name: string
            /// One or two sentences, as the players will read of it.
            Description: string
            /// What an illustrator would draw there.
            Visual: string
        }

    type NewPlaces = { Places: NewPlace list }

    type NodeBeat =
        { What: string
          Lead: string
          Needs: string list }

    /// Call 2: one act's node beats and the new cast they need.
    type Detail =
        { Cast: Cast list
          Beats: NodeBeat list }

    /// An event of an act with a land of its own (#365): its place first, one of that land's, then what happens there.
    type PlacedBeat =
        { Place: string
          What: string
          Lead: string
          Needs: string list }

    /// Call 2 for such an act.
    type PlacedDetail =
        { Cast: Cast list
          Beats: PlacedBeat list }

    type Route =
        {
            Text: string
            /// A cast name, or "anywhere".
            Via: string
        }

    type BeatRoutes = { Beat: string; Routes: Route list }

    /// Call 3: routes for each beat of the act (field Beat is a beat key, from an enum).
    type Routes = { Beats: BeatRoutes list }

    // The reviser (§8): one list per kind of edit. Every key field is an enum that code builds (waiting beats of the
    // current and later acts, cast keys, ids of what is in the world, "anywhere" or "nobody"), so most illegal edits
    // cannot be written; Core refuses the rest (StoryArc.kept).

    type Reword = { Beat: string; What: string }

    /// Via: a cast key, the id of someone or something in the world, or "anywhere".
    type NewRoute =
        { Beat: string
          Text: string
          Via: string }

    /// Toward: a cast key or the id of someone or something in the world.
    type Recast =
        { Beat: string
          From: string
          Toward: string }

    type Replace =
        { Cast: string
          Name: string
          Role: string
          Wants: string }

    /// Owner: a cast key, a person's id, or "nobody".
    type NewOwner = { Act: int; Owner: string }

    type Move = { Beat: string; Act: int }

    /// Needs: cast keys or ids of what is in the world.
    type NewBeat =
        { Act: int
          What: string
          Lead: string
          Needs: string list }

    type NewThroughline = { Throughline: string; Ending: string }

    type Revision =
        {
            Rewords: Reword list
            Routes: NewRoute list
            Recasts: Recast list
            Replacements: Replace list
            Owners: NewOwner list
            Moves: Move list
            /// Node beats (keys) that become their act's turning point.
            Turns: string list
            /// Act breaks only.
            Beats: NewBeat list
            /// Act breaks only.
            Throughline: NewThroughline list
        }

/// The story arc in motion (#211, docs/design/story-arc.md). Pure and with no dice: code decides every key, check,
/// bind, aim, push and revision trigger; the model writes words and answers narrow questions.
module StoryArc =
    /// Acts in a story.
    let actCount = 3

    /// Node beats in a detailed act, by the scale the player asked for (#222). None asked for: as `Full`.
    let nodesOf (world: World) =
        match world.Scale with
        | Some StoryScale.Short -> 2
        | None
        | Some StoryScale.Full -> 3
        | Some StoryScale.Campaign -> 5

    /// Routes each beat needs.
    let routes = 3

    /// The plan was written beforehand in a campaign file (#515), not by the model.
    let fromFile (arc: Arc) = arc.Acts |> List.exists _.Before.IsSome

    /// Node beats reached before an act's turning point is in reach: all but one, so any one may be missed, or as many as a
    /// campaign file's act says (`beforeTurn`).
    let nodesForTurn (world: World) (act: Act) = act.Before |> Option.defaultValue (nodesOf world - 1)

    /// Of a campaign file's act with this many smaller events, those before its turning point: half, rounded up, so that a
    /// slow explorer of a long act comes to it (#515).
    let beforeTurn (events: int) = (events + 1) / 2

    /// Turn pages outside safe places with no arc progress after which the aim's routes move to anywhere and a drift
    /// revision is due; twice this and the aim comes to the party (§7, the push).
    let driftAfter = 8

    /// Turn pages between two revisions that are not act breaks (§8).
    let revisionGap = 8

    /// Turn pages between callbacks, and how long ago a callback's person or place was met and last seen (§7).
    let callbackEvery = 8

    let callbackMet = 8

    let callbackUnseen = 5

    /// The fewest and most steps a front may have.
    let minSteps = 3

    let maxSteps = 5

    /// The longest beat (`What`): page-sized (§10).
    let maxWhat = 200

    /// The longest turning point of an act with a land of its own (#365): it names its place and tells the way on as well.
    let maxTurn = 300

    /// For a second draft: an act is never lost for one long sentence.
    let anyLength = System.Int32.MaxValue

    /// The longest line the arc keeps (as the notebook's).
    let maxLine = Notebook.maxLine

    /// The most edits each trigger allows (§8).
    let editCap (cause: Revision) =
        match cause with
        | BeatLost _ -> 2
        | FrontStopped _ -> 2
        | FrontFilled _ -> 2
        | Drift _ -> 2
        | ActBreak _ -> 6

    // ---------- Words ----------

    /// A name's words: its letters and digits in lower case (as the notebook's question words). Two names with the
    /// same words are the same name.
    let nameWords (name: string) =
        let spaced =
            name.ToLowerInvariant()
            |> String.map (fun letter -> if System.Char.IsLetterOrDigit letter then letter else ' ')

        spaced.Split([| ' ' |], System.StringSplitOptions.RemoveEmptyEntries) |> Array.toList

    let sameName (first: string) (second: string) =
        let words = nameWords first
        not words.IsEmpty && words = nameWords second

    /// Does `text` hold every word of `line`, in its order and with nothing between, whatever the capitals and marks?
    let repeats (line: string) (text: string) =
        let words = nameWords line
        not words.IsEmpty && nameWords text |> List.windowed words.Length |> List.contains words

    /// `text` about the person of this name without the words of `line`, or without its whole clause when fewer than five
    /// others are left: "Oriel is a fence, now afraid" keeps "now afraid", and "Now a fence with a cut on his brow" the cut.
    let private withoutLine (name: string) (line: string) (text: string) =
        let words = nameWords line |> List.map Regex.Escape |> String.concat @"[^\p{L}\p{N}]+"

        Regex.Replace(
            text,
            $@"(?<before>[^,.;:!?]*?)(?<![\p{{L}}\p{{N}}])(?:(?:an?|the)\s+)?{words}(?![\p{{L}}\p{{N}}])(?<after>[^,.;:!?]*)(?<mark>[,.;:!?]*)",
            (fun (clause: Match) ->
                let part (name: string) = clause.Groups[name].Value
                let left = part("before").TrimEnd() + " " + part("after").TrimStart()

                if (nameWords left |> List.except (nameWords name)).Length >= 5 then
                    left.TrimEnd() + part "mark"
                else
                    ""),
            RegexOptions.IgnoreCase
        )

    let private tidy = Notebook.tidy

    /// The word for nobody (a front's owner) and for anywhere (a route's site).
    let nobody = Notebook.nobody

    let anywhere = "anywhere"

    // ---------- Reading the arc ----------

    let actLetter (number: int) = string (char (int 'a' + number - 1))

    let castKey (CastKey key) = key

    let beatKey (BeatKey key) = key

    let tryCast (key: CastKey) (arc: Arc) = arc.Cast |> List.tryFind (fun entry -> entry.Key = key)

    let tryBeat (key: BeatKey) (arc: Arc) = arc.Beats |> List.tryFind (fun beat -> beat.Key = key)

    let tryAct (number: int) (arc: Arc) = arc.Acts |> List.tryFind (fun act -> act.Number = number)

    /// A beat that can still happen: not reached and not lost.
    let waiting (beat: Beat) = beat.Reached.IsNone && beat.Lost.IsNone

    /// The act in play: begun and not ended.
    let current (arc: Arc) = arc.Acts |> List.tryFind (fun act -> act.Began.IsSome && act.Ended.IsNone)

    let beatsOf (number: int) (arc: Arc) = arc.Beats |> List.filter (fun beat -> beat.Act = number)

    /// The act's turning point that can still happen (a lost one is replaced by a revision, §8).
    let turnOf (number: int) (arc: Arc) = beatsOf number arc |> List.tryFind (fun beat -> beat.Turn && beat.Lost.IsNone)

    let reachedNodes (number: int) (arc: Arc) =
        beatsOf number arc |> List.filter (fun beat -> not beat.Turn && beat.Reached.IsSome) |> List.length

    /// The turning point is in reach after `nodesForTurn` node beats, once it has been opened (the push), or when the act's
    /// node beats are written and none of them waits any more (some were lost, #486). In a campaign file's act a lost one
    /// counts as a reached one: nothing writes another in its place (#515).
    let turnInReach (world: World) (number: int) (arc: Arc) =
        let nodes = beatsOf number arc |> List.filter (fun beat -> not beat.Turn)

        let lostNodes (act: Act) = if act.Before.IsSome then nodes |> List.filter _.Lost.IsSome |> List.length else 0

        tryAct number arc
        |> Option.exists (fun act -> reachedNodes number arc + lostNodes act >= nodesForTurn world act)
        || turnOf number arc |> Option.exists _.Opened.IsSome
        || (not nodes.IsEmpty && not (List.exists waiting nodes))

    /// The party stands in a place where nothing presses them: judged safe, or an open job's (#334).
    let isSafe (world: World) = World.isCalm world

    /// The notebook secret made of a beat (its truth is the beat's lead), if there is one.
    let secretOf (notebook: DmNotebook) (beat: Beat) =
        notebook.Secrets |> List.tryFind (fun secret -> secret.Truth = beat.Lead)

    let private foundRoutes (world: World) (beat: Beat) =
        secretOf world.Notebook beat
        |> Option.map (fun secret -> secret.Clues |> List.filter _.FoundOn.IsSome |> List.length)
        |> Option.defaultValue 0

    /// The cast place among a beat's needs, made or not.
    let placeNeed (cast: CastEntry list) (beat: Beat) : CastEntry option =
        beat.Needs
        |> List.tryPick (fun key -> cast |> List.tryFind (fun entry -> entry.Key = key && entry.Kind = CastPlace))

    /// The place of the world that a beat waits at: the first cast place among its needs that is bound.
    let placeOf (arc: Arc) (beat: Beat) : LocationId option =
        beat.Needs
        |> List.tryPick (fun key ->
            match tryCast key arc |> Option.bind _.Bound with
            | Some(EntityRef.Location place, _) -> Some place
            | _ -> None)

    /// The living people whom a beat needs, at its place or in a part of it, while the party is in another of these (#560).
    let private nextDoor (world: World) (arc: Arc) (beat: Beat) : Character list =
        match placeOf arc beat with
        | Some place when World.isAt world place ->
            beat.Needs
            |> List.choose (fun key ->
                match tryCast key arc |> Option.bind _.Bound with
                | Some(EntityRef.Character id, _) -> World.tryCharacter id world
                | _ -> None)
            |> List.filter (fun person ->
                person.Life <> Dead
                && person.Location <> world.PartyLocation
                && World.isAt
                    { world with
                        PartyLocation = person.Location }
                    place)
        | _ -> []

    /// A foe does not walk in on the party: what such a one may do is the encounter budget's and the dangers' to say.
    /// Nor does a companion who was told to wait there (#582).
    let private mayComeIn (person: Character) =
        World.canWalk person && person.Attitude <> Hostile && person.Joined.IsNone

    /// Those of them who come in to the party with the event (#560).
    let comesIn (world: World) (arc: Arc) (beat: Beat) : Character list =
        nextDoor world arc beat |> List.filter mayComeIn

    /// Can what waits for this beat come to the party where it stands: at the beat's place, or in a part of it (#560)? Not in a
    /// part while a thing that the beat needs, or a person who does not come in, is at the whole place: the party must go there.
    let isMetHere (world: World) (arc: Arc) (beat: Beat) =
        let liesAt (place: LocationId) (key: CastKey) =
            match tryCast key arc |> Option.bind _.Bound with
            | Some(EntityRef.Item id, _) ->
                World.tryItem id world |> Option.exists (fun item -> item.Holder = InLocation place)
            | _ -> false

        match placeOf arc beat with
        | Some place when place = world.PartyLocation -> true
        | Some place ->
            World.isAt world place
            && nextDoor world arc beat |> List.forall mayComeIn
            && not (beat.Needs |> List.exists (liesAt place))
        | None -> false

    /// Whether a beat waits behind a way that is still shut (#567).
    let private isCutOff (world: World) (arc: Arc) (beat: Beat) =
        not world.Shut.IsEmpty
        && placeOf arc beat |> Option.exists (World.shutBetween world world.PartyLocation >> Option.isSome)

    /// The main arc's beat that the story leans toward (§7): the turning point when it is in reach, else the waiting
    /// node beat with the most found routes (the first of equals). One beat at a time. None outside an act, or with no
    /// arc.
    let private mainAim (world: World) =
        world.Arc
        |> Option.bind (fun arc ->
            current arc
            |> Option.bind (fun act ->
                let smaller = beatsOf act.Number arc |> List.filter (fun beat -> not beat.Turn && waiting beat)

                let turn =
                    turnOf act.Number arc |> Option.filter (fun beat -> waiting beat || World.isOpenMoment world beat)

                // Not toward what lies behind a shut way (#567), while something waits on this side of it.
                let isTurn =
                    // One that has been told and waits for a deed comes before all.
                    world.Moment.IsSome
                    || turnInReach world act.Number arc
                       && not (
                           turn |> Option.exists (isCutOff world arc)
                           && smaller |> List.exists (isCutOff world arc >> not)
                       )

                if isTurn then
                    turn
                else
                    smaller
                    |> List.indexed
                    // One whose lead the party has and that waits at a place (#469) asks nothing more of the story,
                    // so the story leans on another meanwhile.
                    |> List.sortBy (fun (index, beat) ->
                        isCutOff world arc beat,
                        (beat.Opened.IsSome && (placeNeed arc.Cast beat).IsSome),
                        -(foundRoutes world beat),
                        index)
                    |> List.tryHead
                    |> Option.map snd))

    /// The book still takes turns: an act is in play and it is not closed.
    let inPlay (world: World) = world.Arc |> Option.exists (fun arc -> arc.Closed.IsNone && (current arc).IsSome)

    // ---------- The story a page serves (#272, docs/design/side-quests-in-play.md §3) ----------

    /// One story in the book: the main arc (`Side` None) or a side quest. The rules for beats, clues and cast below read
    /// one of these, so there is one set of rules.
    type Thread =
        {
            Side: SideKey option
            Cast: CastEntry list
            /// The beat it leans toward now.
            Aim: Beat option
        }

    let private threadOf (world: World) (key: SideKey option) : Thread option =
        match key with
        | None ->
            world.Arc
            |> Option.map (fun arc ->
                { Side = None
                  Cast = arc.Cast
                  Aim = mainAim world })
        | Some _ ->
            world.Sides
            |> List.tryFind (fun side -> Some side.Key = key)
            |> Option.map (fun side ->
                { Side = key
                  Cast = side.Cast
                  Aim = if inPlay world then World.sideAim side else None })

    /// The story that the last turn page served: its lines are in the next page's note, and no other's.
    let serving (world: World) = threadOf world world.Serving

    /// The beat the story leans toward now: the served story's.
    let aim (world: World) = serving world |> Option.bind _.Aim

    let private entriesOf (cast: CastEntry list) (keys: CastKey list) =
        keys
        |> List.distinct
        |> List.choose (fun key -> cast |> List.tryFind (fun entry -> entry.Key = key))

    /// What a beat asks for now: the places of its clues until it is opened, then the cast it needs.
    let private asked (thread: Thread) (beat: Beat) =
        entriesOf thread.Cast (if beat.Opened.IsSome then beat.Needs else beat.Routes |> List.choose _.Via)

    /// The world entity a bound entry stands for.
    let entityOf (entry: CastEntry) = entry.Bound |> Option.map fst

    /// A cast entry's notebook clue site, once it is bound to something that still exists.
    let siteOf (world: World) (entry: CastEntry) =
        match entityOf entry with
        | Some(Character id) when world.Characters.ContainsKey id -> Some(WithPerson id)
        | Some(Location id) when world.Locations.ContainsKey id -> Some(AtPlace id)
        | Some(Item id) when world.Items.ContainsKey id -> Some(OnThing id)
        | _ -> None

    /// Whether a bound entry is with the party now (the notebook's `reachable` test, but a dead person or a
    /// destroyed thing is not here). An unbound entry is not.
    let present (world: World) (entry: CastEntry) =
        match entityOf entry with
        | Some(Character id) ->
            World.tryCharacter id world
            |> Option.exists (fun character -> character.Life <> Dead && character.Location = world.PartyLocation)
        | Some(Location id) -> id = world.PartyLocation
        | Some(Item id) ->
            World.tryItem id world |> Option.exists (fun item -> not (item.Tags.Contains "destroyed"))
            && siteOf world entry |> Option.exists (Notebook.reachable world)
        | Some(Quest _)
        | None -> false

    /// A bound entry that is dead or destroyed.
    let gone (world: World) (entry: CastEntry) =
        match entityOf entry with
        | Some(Character id) -> World.tryCharacter id world |> Option.exists (fun character -> character.Life = Dead)
        | Some(Item id) -> World.tryItem id world |> Option.exists (fun item -> item.Tags.Contains "destroyed")
        | _ -> false

    /// The character that a cast entry has become.
    let characterOf (arc: Arc) (key: CastKey) : CharacterId option =
        tryCast key arc
        |> Option.bind entityOf
        |> Option.bind (function
            | Character id -> Some id
            | _ -> None)

    /// The pages of failed deeds after which the great moment ends at a price. Tries count, never pages: whoever looks round loses nothing.
    let tries = 3

    /// Whom the heroes have dealt with already: by a deed or a fight at a great moment (docs/design/deed-turns.md), or elsewhere once
    /// they had turned on the heroes (docs/design/real-dangers.md). Not one who owns the danger of a later act: they have come back.
    let dealtWith (world: World) : Set<CharacterId> =
        let ownsLater (act: int) (id: CharacterId) =
            world.Arc
            |> Option.exists (fun arc ->
                arc.Acts
                |> List.exists (fun other ->
                    other.Number > act && (other.Front.Owner |> Option.bind (characterOf arc)) = Some id))

        // The moment's act was over, so no deed is in the log.
        let elsewhere =
            [ match world.Arc with
              | Some arc ->
                  let over = arc.Acts |> List.filter _.Ended.IsSome |> List.length

                  for KeyValue(key, menace) in world.Menaces do
                      match characterOf arc key |> Option.bind (fun id -> World.tryCharacter id world) with
                      | Some person when
                          menace.Risen.IsSome
                          && person.Attitude <> Hostile
                          && world.PaidFoes.Contains person.Id
                          && not (ownsLater over person.Id)
                          ->
                          person.Id
                      | _ -> ()
              | None -> () ]

        world.Faced
        |> List.collect (fun (act, _, how) ->
            match how with
            | Faced.Deed(_, _, Some owner, true) -> [ owner ]
            | Faced.Fought(true, foes) -> foes
            | _ -> []
            |> List.filter (ownsLater act >> not))
        |> List.append elsewhere
        |> Set.ofList

    /// The served story is here: someone or something its aim asks for now is in the world and with the party. A clue
    /// that can turn up anywhere, or a beat brought to the party, does not make it so. A side quest whose aim has nothing
    /// in the world yet is here with whoever offered the job, or it could never come back. With only its reward left, it
    /// is here with whom or where the party returns to, or at the reward's place: what the party carries is always here.
    let private isHere (world: World) (thread: Thread) =
        let returning =
            world.Sides |> List.tryFind (fun side -> Some side.Key = thread.Side && side.Stage.IsSideReturning)

        let counts (entry: CastEntry) =
            match returning with
            | None -> true
            | Some side ->
                match entityOf entry, side.HandIn with
                | Some(Location _), _ -> true
                | Some(Character id), Some(ContactPerson handIn) -> id = handIn
                | _ -> false

        let bound (entry: CastEntry) = entry.Bound.IsSome && counts entry

        match thread.Aim |> Option.map (asked thread >> List.filter bound) with
        | None -> false
        | Some [] -> thread.Side.IsSome && thread.Cast |> List.tryHead |> Option.exists (present world)
        | Some bound -> bound |> List.exists (present world)

    /// Nothing presses the party now: they stand in a safe place (§7), or the story is a side quest that is not here or
    /// has only its reward left.
    let waits (world: World) =
        isSafe world
        || (match World.servedSide world with
            | Some side -> not side.Stage.IsSideRunning || serving world |> Option.forall (isHere world >> not)
            | None -> false)

    /// The cast entries the story may bring in now (§6): the aim's route sites until its lead is earned, then the
    /// cast it needs. Unbound only.
    let due (world: World) : CastEntry list =
        match serving world with
        | Some({ Aim = Some beat } as thread) -> asked thread beat |> List.filter _.Bound.IsNone
        | _ -> []

    /// The aim beat when its "next turn" line is due on the next page (§7): opened, every needed entry bound and with
    /// the party. The only line that makes a beat happen.
    let nextTurn (world: World) =
        match world.Arc, serving world with
        | Some arc, Some({ Aim = Some beat } as thread) when beat.Opened.IsSome && waiting beat && arc.Closed.IsNone ->
            // Every bound need is with the party; an unbound one is offered on the same page (it is due), since some
            // can never be bound by name (a guild, a crowd: smoke run, 17 Dec).
            let ready =
                beat.Pushed.IsSome
                || beat.Needs
                   |> List.forall (fun key ->
                       entriesOf thread.Cast [ key ]
                       |> List.exists (fun entry -> entry.Bound.IsNone || present world entry))

            if ready then Some beat else None
        | _ -> None

    /// The last act has ended, by its turning point or because none of its events could still happen (#564): the next turn
    /// page closes the book (§6).
    let closing (world: World) =
        match world.Arc with
        | Some arc when arc.Closed.IsNone -> arc.Acts |> List.tryLast |> Option.exists (fun act -> act.Ended.IsSome)
        | _ -> false

    /// This page may be the book's last (#569, docs/design/last-page.md): the last act was over as it began, and no fight is on
    /// or was: a page that only ends a fight is a round.
    /// `before`: the world as the page begins; `now`: as far as the page has come.
    let mayClose (before: World) (now: World) = closing before && before.Combat.IsNone && now.Combat.IsNone

    /// The page on which the last act was settled: by a deed (docs/design/deed-turns.md), or in an older story by its turning point.
    /// None when that was lost (#564).
    let settledOn (world: World) (arc: Arc) : int option =
        arc.Acts
        |> List.tryLast
        |> Option.bind (fun act ->
            if world.Faced |> List.exists (fun (number, _, _) -> number = act.Number) then
                act.Ended
            else
                beatsOf act.Number arc |> List.filter _.Turn |> List.tryPick _.Reached)

    /// The book is closed: it takes no more turns.
    let closed (world: World) = world.Arc |> Option.exists (fun arc -> arc.Closed.IsSome)

    // ---------- Drafts into the arc ----------

    // ---------- Keys in the model's words (#288) ----------

    // The label the reviser's list puts before a beat ("[a1] act 1 [turning point]: "), written back.
    let private beatLabel = Regex(@"^\s*(\[[a-j]\d+\]\s*)?(act \d+\s*)?(\[turning point\]:?\s*)?")

    let private bracketed = Regex(@"(\s*)(\b(?:the|a|an)\s+)?\[([^\[\]]+)\]", RegexOptions.IgnoreCase)

    let private slug = Regex(@"^[a-z0-9]+(-[a-z0-9]+)+$")

    /// The name behind a cast key or a world id.
    let private namedBy (world: World) (cast: CastEntry list) (key: string) =
        cast
        |> List.tryFind (fun entry -> castKey entry.Key = key)
        |> Option.map _.Name
        |> Option.orElseWith (fun () -> World.tryCharacter (CharacterId key) world |> Option.map _.Name)
        |> Option.orElseWith (fun () -> World.tryItem (ItemId key) world |> Option.map _.Name)
        |> Option.orElseWith (fun () -> world.Locations.TryFind(LocationId key) |> Option.map _.Name)
        |> Option.orElseWith (fun () -> world.Quests.TryFind(QuestId key) |> Option.map _.Title)

    /// The words without the keys the model was shown beside the names and wrote back ("[k5]", "[the-descent]",
    /// "[a1]"): the name in their place, or nothing where the name is already there. Players never read the arc, but
    /// the Resolver's note and the beat question do, and neither knows a cast key.
    let unkey (world: World) (cast: CastEntry list) (text: string) : string =
        let text = beatLabel.Replace(text, "", 1)

        let bare (name: string) =
            if name.StartsWith("the ", StringComparison.OrdinalIgnoreCase) then name.Substring 4 else name

        let replaced (found: Match) =
            let space = found.Groups[1].Value
            let article = found.Groups[2].Value
            let inner = found.Groups[3].Value
            let before = text.Substring(0, found.Index)

            match namedBy world cast inner with
            | Some name when (article = "" && before.EndsWith(bare name, StringComparison.OrdinalIgnoreCase)) -> ""
            | Some name when name.StartsWith("the ", StringComparison.OrdinalIgnoreCase) -> space + name
            | Some name -> space + article + name
            // A slug of nothing in the world is still words; an unknown key stays as written.
            | None when slug.IsMatch inner ->
                // "the [the-saltmarsh-ledger]": one article.
                let article = if inner.StartsWith "the-" then "" else article
                space + article + inner.Replace('-', ' ')
            | None when Regex.IsMatch(inner, @"^[a-z]\d+$") -> found.Value
            | None -> space + article + inner

        let named = bracketed.Replace(text, MatchEvaluator replaced)

        // "[k1] (Saint Orla's Steps)" names it twice.
        Regex.Replace(named, @"(?<name>\b[^()\[\],.]{3,}?) \(\k<name>\)", "${name}", RegexOptions.IgnoreCase).Trim()

    /// The last act's moment that nobody has read yet for whether it leaves the story's question open: from the page after the act's
    /// beginning, when the reviser has had its say. An old story's too. Never a campaign file's.
    let unweighed (world: World) (page: int) : (Arc * Beat) option =
        match world.Arc with
        | Some arc when arc.Closed.IsNone && not (fromFile arc) ->
            current arc
            |> Option.filter (fun act ->
                act.Detailed
                && act.Began |> Option.exists (fun began -> began < page)
                && arc.Acts |> List.forall (fun other -> other.Number <= act.Number))
            |> Option.bind (fun act -> turnOf act.Number arc)
            |> Option.filter (fun beat -> waiting beat && not (world.Weighed.Contains beat.Key))
            |> Option.map (fun beat -> arc, beat)
        | _ -> None

    /// The model's words as the arc keeps them.
    let private words (world: World) (cast: CastEntry list) (text: string) = unkey world cast (tidy text)

    /// Is a cast entry of this kind someone who acts: a character in the world, who can want something and own a front?
    let canAct (kind: CastKind) =
        match kind with
        | CastPerson
        | CastCreature -> true
        | CastPlace
        | CastThing -> false

    let private castKindOf (kind: ArcDraft.Kind) =
        match kind with
        | ArcDraft.Person -> CastPerson
        | ArcDraft.Creature -> CastCreature
        | ArcDraft.Place -> CastPlace
        | ArcDraft.Thing -> CastThing

    let private kindMatches (kind: CastKind) (entity: EntityRef) =
        match kind, entity with
        | CastPerson, Character _
        | CastCreature, Character _
        | CastPlace, Location _
        | CastThing, Item _ -> true
        | _ -> false

    /// Is this one person, creature or thing by name? "The", "a" and "an" do not count (#537, #510): a page made the plan's "The Iron
    /// Sentry" as "Iron Sentry", so the plan called for it again after its death, and "The Salt Cask" was made beside the Salt Cask. Numbers and the words' order count.
    let private isSameEntity (first: string) (second: string) =
        let words name = nameWords name |> Names.withoutArticles |> Seq.toList

        not (words first).IsEmpty && words first = words second

    /// A non-player, place or thing already in the world with this name and kind: the entry is bound at once (§6).
    let private inWorld (world: World) (kind: CastKind) (name: string) =
        match kind with
        | CastPerson
        | CastCreature ->
            world.Characters.Values
            |> Seq.tryFind (fun character ->
                character.Kind = NonPlayer
                && not (World.isAway world character)
                && (isSameEntity character.Name name
                    // The band they led went by it (docs/design/gangs.md).
                    || world.Bands
                       |> List.exists (fun band -> band.Leader = character.Id && isSameEntity band.Called name)))
            |> Option.map (fun character -> Character character.Id)
        | CastPlace ->
            world.Locations.Values
            |> Seq.tryFind (fun location -> Slug.samePlace name location.Name)
            |> Option.map (fun location -> Location location.Id)
        | CastThing ->
            world.Items.Values
            |> Seq.tryFind (fun item -> isSameEntity item.Name name)
            |> Option.map (fun item -> Item item.Id)

    let private partyMember (world: World) (name: string) =
        // A companion who waits somewhere is of the party still (#582).
        world.Characters.Values
        |> Seq.exists (fun person ->
            (List.contains person.Id world.Party || World.isAway world person) && sameName person.Name name)

    /// The highest number among `keys` that are `prefix` and a number ("k3", "a2"); 0 when none is.
    let private highest (prefix: string) (keys: string list) =
        keys
        |> List.choose (fun key ->
            match key.StartsWith prefix, System.Int32.TryParse(key.Substring(min prefix.Length key.Length)) with
            | true, (true, number) -> Some number
            | _ -> None)
        |> List.fold max 0

    /// The next free cast keys after `taken` ("k1", "k2", ...; `prefix` "s1k" for a side quest's), never reused.
    let castKeys (prefix: string) (taken: CastEntry list) =
        let next = 1 + highest prefix (taken |> List.map (_.Key >> castKey))
        Seq.initInfinite (fun index -> CastKey $"{prefix}{next + index}")

    /// New cast entries from drafts: tidy, named, a party member dropped, not twice, not already in `known` (a name
    /// already there is the same entry). Each problem is a line.
    let castOf
        (prefix: string)
        (world: World)
        (page: int)
        (known: CastEntry list)
        (drafts: ArcDraft.Cast list)
        : CastEntry list * string list =
        let folder (entries: CastEntry list, problems: string list) (draft: ArcDraft.Cast) =
            let name = tidy draft.Name
            let kind = castKindOf draft.Kind

            if name = "" then
                entries, problems @ [ "a cast entry has no name" ]
            elif partyMember world name then
                // Dropped, not refused: the retry often cast them again, and a sequel lost its whole arc for it (#223). A need
                // or front that names them is then nobody's, and the party is always there.
                entries, problems
            // A place and a thing or person may share a name (#469: a thing by a place's name took the place out).
            elif
                (known @ entries)
                |> List.exists (fun entry -> sameName entry.Name name && (entry.Kind = CastPlace) = (kind = CastPlace))
            then
                entries, problems
            elif tidy draft.Role = "" then
                entries, problems @ [ $"{name} has no role" ]
            else
                let key = Seq.head (castKeys prefix (known @ entries))
                let met = inWorld world kind name

                let entry =
                    { Key = key
                      Kind = kind
                      Name = name
                      Role = tidy draft.Role
                      Wants =
                        match tidy draft.Wants with
                        | wants when canAct kind && wants <> "" -> Some wants
                        | _ -> None
                      Bound = met |> Option.map (fun entity -> entity, page)
                      Safe = kind = CastPlace && draft.Safety = ArcDraft.Safe
                      Hub = if kind = CastPlace then Some draft.Hub.IsHub else None
                      // Someone the world has keeps their own.
                      Pronouns =
                        match met |> Option.bind (World.pronounsOf world) with
                        | Some theirs -> Some theirs
                        | None -> if canAct kind then draft.Pronouns else None }

                entries @ [ entry ], problems

        drafts |> List.fold folder ([], [])

    /// Everyone the arc must have: the brief's people (#222), whose line is their look too, then those given (#331).
    let askedPeople (world: World) : GivenPerson list =
        [ for brief in Option.toList world.Brief do
              for person in brief.People ->
                  { Name = person.Name
                    Pronouns = person.Pronouns
                    Role = person.Nature
                    Look = Some(person.Nature.TrimEnd '.')
                    Talk = None
                    Sheet = None }
          yield! world.Given ]

    /// The person given to the arc, or to an earlier book's (#343), under this name (#331).
    let given (world: World) (name: string) : GivenPerson option =
        world.Given @ world.KeptPeople |> List.tryFind (fun person -> sameName person.Name name)

    /// Those people and the brief's places as cast drafts, so the model never has to copy them.
    let private askedCast (world: World) : ArcDraft.Cast list =
        let places = world.Brief |> Option.map _.Places |> Option.defaultValue []

        (askedPeople world
         |> List.filter (fun person -> not (partyMember world person.Name))
         |> List.map (fun person ->
             { Name = person.Name
               Kind = ArcDraft.Person
               Role = person.Role
               Wants = ""
               Safety = ArcDraft.Dangerous
               Hub = ArcDraft.NotHub
               Pronouns = person.Pronouns }))
        @ (places
           |> List.map (fun place ->
               { Name = place.Name
                 Kind = ArcDraft.Place
                 Role = place.About
                 Wants = ""
                 Safety = if place.Safe then ArcDraft.Safe else ArcDraft.Dangerous
                 Hub = ArcDraft.NotHub
                 Pronouns = None }))

    /// The player asked for this cast entry (#222): it stays in the cast even while nothing uses it.
    let askedFor (world: World) (entry: CastEntry) =
        askedCast world |> List.exists (fun draft -> sameName draft.Name entry.Name)

    /// How a person the player asked for looks: the player's own words, so nothing of the arc's (#222). None for anyone else.
    let askedLook (world: World) (name: string) : string option =
        askedPeople world @ world.KeptPeople
        |> List.tryFind (fun person -> sameName person.Name name)
        |> Option.bind _.Look

    /// The entry of the arc's cast, or a side quest's, that has this name, bound or not, of any kind: the writer sometimes casts
    /// a band of creatures as a thing. Names compare as when one of the cast is made again (#356).
    let castNamed (world: World) (name: string) : CastEntry option =
        (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)
        |> List.tryFind (fun entry -> Names.nameKey entry.Name = Names.nameKey name)

    /// The secret role of the person of this name (#489). None when they have none: the player asked for them, or it is one or
    /// two words ("a guard"), which any text about them may hold (#505).
    let private secretRole (world: World) (name: string) : string option =
        castNamed world name
        |> Option.map _.Role
        |> Option.filter (fun role ->
            (nameWords role |> List.except [ "a"; "an"; "the" ]).Length > 2
            && (given world name).IsNone
            && (askedLook world name).IsNone)

    /// A text about the person of this name without the secret role that a page's answer sometimes writes as how they look (#489,
    /// #505); "" when it says nothing else.
    let withoutRole (world: World) (name: string) (text: string) : string =
        match secretRole world name with
        | Some role when repeats role text ->
            let left = (withoutLine name role text).Trim()
            let news = List.except (nameWords name) (nameWords left)
            if news.IsEmpty then "" else string (System.Char.ToUpperInvariant left[0]) + left[1..]
        | _ -> text

    /// Somebody just made, whose look does not say their secret role: by their `Visual` when it says nothing else. The role
    /// is then their Concept, which only the DM's side reads.
    let withPublicLook (world: World) (person: Character) : Character =
        match secretRole world person.Name with
        | Some role when repeats role person.Description ->
            { person with
                Description =
                    match withoutRole world person.Name person.Description with
                    | "" -> person.Visual
                    | look -> look
                Concept = if repeats role person.Concept then person.Concept else role }
        | _ -> person

    /// The pronouns the arc gave whoever it cast under this name (#311).
    let castPronouns (world: World) (name: string) : Pronouns option =
        world.Arc
        |> Option.bind (fun arc ->
            arc.Cast |> List.tryFind (fun entry -> canAct entry.Kind && sameName entry.Name name))
        |> Option.bind _.Pronouns

    /// The entry of this name; a place before a namesake that is none.
    let keyOfName (cast: CastEntry list) (name: string) =
        cast
        |> List.filter (fun entry -> sameName entry.Name name)
        |> List.sortBy (fun entry -> entry.Kind <> CastPlace)
        |> List.tryHead
        |> Option.map _.Key

    /// Cast names into keys, each once. A name not in the cast is dropped (step 1 spike, 17 Dec: 3 of 9 spines named
    /// a place they never cast, and the retry often repeated it), so the list never fails the draft.
    let private needsOf (cast: CastEntry list) (_what: string) (names: string list) : CastKey list * string list =
        names
        |> List.collect (fun name -> cast |> List.filter (fun entry -> sameName entry.Name name) |> List.map _.Key)
        |> List.distinct,
        []

    let lineProblems (what: string) (limit: int) (text: string) =
        match tidy text with
        | "" -> [ $"{what} is empty" ]
        | line when line.Length > limit -> [ $"{what} is longer than {limit} characters" ]
        | _ -> []

    let beatLengthOf (longest: int) (what: string) (text: string) =
        if text.Trim().Length > longest then
            [ $"{what} is longer than {longest} characters: write one page-sized event" ]
        else
            []

    let beatLength = beatLengthOf maxWhat

    /// The arc from the spine (call 1), before the opening page (`page` 0). The story starts at `start` (in the world
    /// already): it is the first cast entry, bound at once. Act 1 begins; its node beats come from call 2. Every
    /// problem is a line, for the retry.
    let ofSpine (world: World) (start: LocationId) (page: int) (spine: ArcDraft.Spine) : Result<Arc, string list> =
        let startEntry =
            World.tryLocation start world
            |> Option.map (fun place ->
                { Key = CastKey "k1"
                  Kind = CastPlace
                  Name = place.Name
                  Role = "where the story begins"
                  Wants = None
                  Bound = Some(Location start, page)
                  Safe = false
                  Hub = None
                  Pronouns = None })
            |> Option.toList

        let named, castProblems = castOf "k" world page startEntry (askedCast world @ spine.Cast)

        // The brief does not say whether its places are hubs (#272), so the hub question is asked about them.
        let drafted =
            named |> List.map (fun entry -> if askedFor world entry then { entry with Hub = None } else entry)

        let cast = startEntry @ drafted

        let acts, actProblems =
            spine.Acts
            |> List.truncate actCount
            |> List.indexed
            |> List.map (fun (index, draft) ->
                let number = index + 1
                let front = draft.Front
                let steps = front.Steps |> List.map tidy |> List.filter ((<>) "") |> List.truncate maxSteps

                let owner, ownerProblems =
                    match tidy front.Owner with
                    | owner when owner = "" || sameName owner nobody -> None, []
                    | owner ->
                        match cast |> List.tryFind (fun entry -> sameName entry.Name owner) with
                        | Some entry when canAct entry.Kind -> Some entry.Key, []
                        // A place or thing as owner (a curse, a relic): a danger that is no one's plan (step 1 spike,
                        // 17 Dec: 4 of 9 spines did this).
                        | Some _ -> None, []
                        // Not in the cast: nobody's (as an unknown need is dropped).
                        | None -> None, []

                let needs, needProblems = needsOf cast $"act {number}'s turning point" draft.TurningPoint.Needs

                let turn =
                    { Key = BeatKey $"{actLetter number}1"
                      Act = number
                      What = words world cast draft.TurningPoint.What
                      Lead = words world cast draft.TurningPoint.Lead
                      Turn = true
                      Needs = needs
                      Routes = []
                      Opened = None
                      Pushed = None
                      Reached = None
                      Lost = None
                      Waits = None }

                let act =
                    { Number = number
                      Question = tidy draft.Question
                      Front =
                        { Name = tidy front.Name
                          Owner = owner
                          Wants = tidy front.Wants
                          Steps = steps }
                      Began = if number = 1 then Some page else None
                      Ended = None
                      Detailed = false
                      Before = None
                      Land = None }

                let problems =
                    lineProblems $"act {number}'s question" maxLine draft.Question
                    @ lineProblems $"act {number}'s front name" maxLine front.Name
                    // May be empty (#223): only its owner's agenda uses it, and leaves an empty one out.
                    @ (if tidy front.Wants = "" then
                           []
                       else
                           lineProblems $"act {number}'s front's wants" maxLine front.Wants)
                    @ (if steps.Length < minSteps then
                           [ $"act {number}'s front has {steps.Length} steps; it needs {minSteps} to {maxSteps}" ]
                       else
                           [])
                    @ lineProblems $"act {number}'s turning point" maxLine draft.TurningPoint.What
                    @ beatLength $"act {number}'s turning point" draft.TurningPoint.What
                    @ lineProblems $"act {number}'s turning point's lead" maxLine draft.TurningPoint.Lead
                    @ ownerProblems
                    @ needProblems

                (act, turn), problems)
            |> List.unzip

        // Only those who act are present; a place or thing named there (the start place, often) is dropped (step 1 spike).
        let named, presentProblems = needsOf cast "the opening" spine.Opening.Present

        let present =
            named
            |> List.filter (fun key -> cast |> List.exists (fun entry -> entry.Key = key && canAct entry.Kind))

        let problems =
            castProblems
            @ (if startEntry.IsEmpty then [ "the start place is not in the world" ] else [])
            @ (if spine.Acts.Length < actCount then
                   [ $"the spine has {spine.Acts.Length} acts; it needs {actCount}" ]
               else
                   [])
            @ lineProblems "the throughline" maxLine spine.Throughline
            @ lineProblems "the ending question" maxLine spine.Ending
            @ lineProblems "the opening's situation" maxLine spine.Opening.Situation
            @ presentProblems
            @ List.concat actProblems

        match problems with
        | [] ->
            Ok
                { Throughline = tidy spine.Throughline
                  Ending = tidy spine.Ending
                  Opening =
                    { Place = CastKey "k1"
                      Situation = tidy spine.Opening.Situation
                      Present = present }
                  Acts = List.map fst acts
                  Beats = List.map snd acts
                  Cast = cast
                  Closed = None
                  Truth = None }
        | _ -> Error problems

    /// The next free beat keys of an act ("a2", "a3", ...), never reused.
    let private beatKeys (number: int) (arc: Arc) =
        // Over every beat, a moved one too: it keeps its key in its new act.
        let next = 1 + highest (actLetter number) (arc.Beats |> List.map (_.Key >> beatKey))
        Seq.initInfinite (fun index -> BeatKey $"{actLetter number}{next + index}")

    /// An act's `nodes` node beats and their new cast (no routes yet: call 3). Each problem is a line. `longest`: how long
    /// each beat may be, by its number from 0.
    let ofDetailOf
        (longest: int -> int)
        (nodes: int)
        (world: World)
        (page: int)
        (number: int)
        (arc: Arc)
        (detail: ArcDraft.Detail)
        : Result<Beat list * CastEntry list, string list> =
        let added, castProblems = castOf "k" world page arc.Cast detail.Cast
        let cast = arc.Cast @ added
        let drafts = detail.Beats |> List.truncate nodes

        let beats, beatProblems =
            drafts
            |> List.zip (beatKeys number arc |> Seq.take drafts.Length |> Seq.toList)
            |> List.mapi (fun index (key, draft) ->
                let what = $"beat {index + 1}"
                let needs, needProblems = needsOf cast what draft.Needs

                { Key = key
                  Act = number
                  // Never cut: `longest` says when it is too long.
                  What = unkey world cast (Notebook.oneLine draft.What)
                  Lead = words world cast draft.Lead
                  Turn = false
                  Needs = needs
                  Routes = []
                  Opened = None
                  Pushed = None
                  Reached = None
                  Lost = None
                  Waits = None },
                lineProblems what (max maxLine (longest index)) draft.What
                @ beatLengthOf (longest index) what draft.What
                @ lineProblems $"{what}'s lead" (max maxLine (longest index)) draft.Lead
                @ needProblems)
            |> List.unzip

        let problems =
            castProblems
            @ (if drafts.Length < nodes then
                   [ $"the act has {drafts.Length} node beats; it needs {nodes}" ]
               else
                   [])
            @ List.concat beatProblems

        match problems with
        | [] -> Ok(beats, added)
        | _ -> Error problems

    /// `ofDetailOf` with as many node beats as the story's length asks for (`nodesOf`).
    let ofDetail (world: World) = ofDetailOf (fun _ -> maxWhat) (nodesOf world) world

    /// The beats of an act with their routes from call 3: each beat keeps its first `routes` usable routes, and every
    /// beat must have that many. A route's site is a cast name or anywhere.
    let withRoutes
        (cast: CastEntry list)
        (beats: Beat list)
        (drafted: ArcDraft.Routes)
        : Result<Beat list, string list> =
        let routed =
            beats
            |> List.map (fun beat ->
                let drafts =
                    drafted.Beats |> List.filter (fun entry -> entry.Beat = beatKey beat.Key) |> List.collect _.Routes

                let made, problems =
                    drafts
                    |> List.fold
                        (fun (made: Route list, problems: string list) draft ->
                            match words Evolve.empty cast draft.Text with
                            | "" -> made, problems
                            | text ->
                                match tidy draft.Via with
                                | via when via = "" || sameName via anywhere ->
                                    made @ [ { Text = text; Via = None } ], problems
                                | via ->
                                    match keyOfName cast via with
                                    | Some key -> made @ [ { Text = text; Via = Some key } ], problems
                                    | None ->
                                        made,
                                        problems
                                        @ [ $"a route to {beatKey beat.Key} is at '{via}', who is not in the cast" ])
                        ([], [])

                let kept = made |> List.truncate routes

                { beat with Routes = kept },
                problems
                @ (if kept.Length < routes then
                       [ $"{beatKey beat.Key} has {kept.Length} usable routes; it needs {routes}" ]
                   else
                       []))

        match routed |> List.collect snd with
        | [] -> Ok(List.map fst routed)
        | problems -> Error problems

    /// What is wrong with an arc, by its own rules (§5): every waiting beat of a detailed, unended act has at least
    /// `routes` routes; every need and route site is a cast key; every cast entry is used; each act from the current
    /// one on has a turning point that can still happen.
    let problems (arc: Arc) : string list =
        let keys = arc.Cast |> List.map _.Key |> Set.ofList

        let openActs = arc.Acts |> List.filter (fun act -> act.Ended.IsNone) |> List.map _.Number |> Set.ofList

        let detailed = arc.Acts |> List.filter (fun act -> act.Detailed) |> List.map _.Number |> Set.ofList

        let beatProblems =
            arc.Beats
            |> List.collect (fun beat ->
                let name = beatKey beat.Key

                [ if
                      waiting beat
                      && openActs.Contains beat.Act
                      && detailed.Contains beat.Act
                      && beat.Routes.Length < routes
                  then
                      yield $"{name} has {beat.Routes.Length} routes"
                  for need in beat.Needs do
                      if not (keys.Contains need) then
                          yield $"{name} needs {castKey need}, which is not in the cast"
                  for route in beat.Routes do
                      match route.Via with
                      | Some via when not (keys.Contains via) ->
                          yield $"a route to {name} is at {castKey via}, not in the cast"
                      | _ -> () ])

        let used =
            Set.unionMany
                [ arc.Beats |> List.collect (fun beat -> beat.Needs @ List.choose _.Via beat.Routes) |> Set.ofList
                  arc.Acts |> List.choose _.Front.Owner |> Set.ofList
                  Set.ofList (arc.Opening.Place :: arc.Opening.Present) ]

        let unused =
            arc.Cast
            |> List.filter (fun entry -> not (used.Contains entry.Key))
            |> List.map (fun entry -> $"{entry.Name} is in the cast but nothing uses them")

        let turnless =
            openActs
            |> Set.toList
            |> List.filter (fun number -> (turnOf number arc |> Option.filter waiting).IsNone)
            |> List.map (fun number -> $"act {number} has no turning point that can still happen")

        beatProblems @ unused @ turnless

    /// Unbound cast entries nothing in the arc uses: no beat needs them or has a route at them, no front is theirs,
    /// and they are not in the opening. The writer often names extras (step 1 spike, 17 Dec); code drops them.
    let unused (arc: Arc) : Set<CastKey> =
        let used =
            Set.unionMany
                [ arc.Beats |> List.collect (fun beat -> beat.Needs @ List.choose _.Via beat.Routes) |> Set.ofList
                  arc.Acts |> List.choose _.Front.Owner |> Set.ofList
                  Set.ofList (arc.Opening.Place :: arc.Opening.Present) ]

        arc.Cast
        |> List.filter (fun entry -> entry.Bound.IsNone && not (used.Contains entry.Key))
        |> List.map _.Key
        |> Set.ofList

    /// The cast entries the aim's clue routes are at that are not in the world yet (Ryan, 17 Dec: "Site clues at
    /// once"): code makes or picks them now, so the clues can be found as soon as the party looks. Only before the
    /// aim is opened (its routes lead to it); the cast it needs is offered by the note (`due`).
    /// None while the act is in another land (#365): whoever knows of it is made there, once the party is. An event opened on
    /// the way there has had nobody made for it, so then its own are among them too.
    let unsited (world: World) : CastEntry list =
        let openedAway =
            match world.Arc |> Option.map (fun arc -> arc, current arc) with
            | Some(arc, Some act) when act.Number > 1 && act.Land.IsSome && world.Serving.IsNone ->
                beatsOf act.Number arc
                |> List.filter (fun beat -> waiting beat && beat.Opened.IsSome)
                |> List.collect _.Routes
                |> List.choose _.Via
                |> entriesOf arc.Cast
                |> List.filter _.Bound.IsNone
            | _ -> []

        match aim world with
        | _ when World.isAbroad world && world.Serving.IsNone -> []
        | Some beat when beat.Opened.IsNone -> due world @ openedAway |> List.distinctBy _.Key
        | _ -> openedAway

    /// An entry's namesake already in the world, of its kind (picked, not made).
    let namesake (world: World) (entry: CastEntry) = inWorld world entry.Kind entry.Name

    // ---------- After a page: binding ----------

    /// The entities a page's events created, by name and kind.
    let private created (events: Event list) =
        events
        |> List.choose (fun event ->
            match event with
            | CharacterCreated character when character.Kind = NonPlayer ->
                Some(character.Name, Character character.Id)
            | LocationCreated location -> Some(location.Name, Location location.Id)
            | ItemCreated item -> Some(item.Name, Item item.Id)
            | _ -> None)

    /// The arc writer's choices for its own place, now in the world: safe or not (`PlaceJudged`), a hub or not
    /// (`HubJudged`). Nothing that was answered already is answered again.
    let choices (world: World) (entry: CastEntry) (place: LocationId) : Event list =
        [ if not (world.Judged.ContainsKey place) then
              PlaceJudged(place, entry.Safe)
          match entry.Hub with
          | Some hub when not (world.Hubs.ContainsKey place) -> HubJudged(place, hub)
          | _ -> () ]

    /// The arc writer's hub answers for the places it cast that the world already had when the arc was drafted (#508): no
    /// page makes them, so `bindIn` never meets them. Their safe answer is not taken: the plot step after page 0 asks the
    /// safe question about each, from its description.
    let hubsHeld (world: World) (cast: CastEntry list) : Event list =
        cast
        |> List.choose (fun entry ->
            match entry.Bound, entry.Hub with
            | Some(Location place, _), Some hub when not (world.Hubs.ContainsKey place) -> Some(place, hub)
            | _ -> None)
        |> List.distinctBy fst
        |> List.map HubJudged

    /// The entries of `cast` that `events` bring in (§6): an unbound entry whose name has the same words as something
    /// they created, of its kind (but for "the"). A place of the writer's own carries its `choices`.
    let private bindIn (page: int) (world: World) (events: Event list) (cast: CastEntry list) : Event list =
        created events
        |> List.fold
            (fun (matched: (CastEntry * EntityRef) list) (name, entity) ->
                match
                    cast
                    |> List.tryFind (fun entry ->
                        entry.Bound.IsNone
                        && kindMatches entry.Kind entity
                        && (match entry.Kind with
                            | CastPlace -> Slug.samePlace entry.Name name
                            | CastPerson
                            | CastCreature
                            | CastThing -> isSameEntity entry.Name name)
                        && not (matched |> List.exists (fun (held, _) -> held.Key = entry.Key)))
                with
                | Some entry -> matched @ [ entry, entity ]
                | None -> matched)
            []
        |> List.collect (fun (entry, entity) ->
            CastBound(entry.Key, entity, page)
            :: (match entity with
                | Location place -> choices world entry place
                | _ -> []))

    /// The cast bound by page `page`'s events (`bindIn`): the arc's and every open side quest's, served or not.
    let bind (world: World) (page: int) (events: Event list) : Event list =
        [ yield! world.Arc |> Option.map _.Cast |> Option.toList
          for side in world.Sides do
              if not side.Stage.IsSideEnded then
                  yield side.Cast ]
        |> List.mapFold
            (fun world cast ->
                let bound = bindIn page world events cast
                bound, Evolve.fold world bound)
            world
        |> fst
        |> List.concat

    /// The places a question is asked about after a page (§7): the party's place and the places the page created, but not
    /// those with an answer already (`world.Judged` for the safe-place question, `world.Hubs` for the hub question).
    let unjudged (answers: Map<LocationId, bool>) (world: World) (events: Event list) : LocationId list =
        let made =
            events
            |> List.choose (fun event ->
                match event with
                | LocationCreated location -> Some location.Id
                | _ -> None)

        world.PartyLocation :: made
        |> List.distinct
        |> List.filter (fun place -> world.Locations.ContainsKey place && not (answers.ContainsKey place))

    // ---------- After a page: the act ----------

    /// The act's end on page `page`, and the next one's beginning (the next act is detailed by the caller).
    let ended (arc: Arc) (page: int) (act: int) : Event list =
        ActEnded(act, page)
        :: (tryAct (act + 1) arc |> Option.map (fun next -> ActBegan(next.Number, page)) |> Option.toList)

    /// The arc events of a reached beat on page `page` (§7). A turning point only begins the act's great moment: what the heroes
    /// do about it ends the act (`Deeds`, docs/design/deed-turns.md). A campaign file's ends it here: that one has waited
    /// already for what the file asks of the heroes.
    let reached (arc: Arc) (page: int) (beat: Beat) : Event list =
        BeatReached(beat.Key, page) :: (if beat.Turn && fromFile arc then ended arc page beat.Act else [])

    // ---------- The way to an event (#469, docs/design/way-to-event.md) ----------

    /// The places an event may be given: where the story starts, then the cast's places, as many as have answer words.
    let eventPlaces (start: CastKey) (cast: CastEntry list) : CastEntry list =
        (cast |> List.filter (fun entry -> entry.Key = start))
        @ (cast |> List.filter (fun entry -> entry.Kind = CastPlace && entry.Key <> start))
        |> List.truncate 6

    /// A place's name without a leading "The".
    let bareName (name: string) =
        if name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) then name.Substring 4 else name

    /// Whether the words name the place (its name without a leading "The").
    let namesPlace (place: CastEntry) (text: string) =
        text.Contains(bareName place.Name, StringComparison.OrdinalIgnoreCase)

    /// A clause after the first that tells what somebody does meanwhile, or what a thing holds: a place in it is not
    /// where the event is.
    let private asideClause =
        Regex(@"^(\w+ing|its|their|his|her|which|who|whose|where|while|as|despite|even)\b", RegexOptions.IgnoreCase)

    /// What puts an event at the place named next. "of" only after a part of a place ("the edge of"), and not where
    /// something goes ("toward the edge of").
    let private putsAt =
        @"(\b(in|at|near|inside|within|on|upon|outside|beneath|below|under|above|behind|beside|by|around|along|across|through|throughout|before|against)\s+(the\s+)?"
        + @"|(?<!\b(toward|towards|to|into)\s+(the\s+)?(\w+\s+)?)\b(edge|mouth|shadows?|steps|centre|center|middle|floor|walls?|depths|entrance|threshold|alley|corner|heart|base|foot|doors?|top|bottom|side|alcove|gloom|ruins)\s+of\s+(the\s+)?)"

    /// The one of these places that an event's own words put it in, at or near (#551, docs/design/act-places.md): the first
    /// such place of its first clause that has one, or the place a clause begins with.
    let placeByWords (places: string list) (what: string) : string option =
        let clauses =
            match what.Split([| ", "; "; "; ". " |], StringSplitOptions.RemoveEmptyEntries) |> List.ofArray with
            | [] -> []
            | first :: rest -> first :: (rest |> List.filter (asideClause.IsMatch >> not))

        let inClause (clause: string) =
            places
            |> List.choose (fun place ->
                let name = Regex.Escape(bareName place) + @"\b(?!')"
                let found = Regex.Match(clause, putsAt + name, RegexOptions.IgnoreCase)

                if Regex.IsMatch(clause, @"^(the\s+)?" + name, RegexOptions.IgnoreCase) then
                    Some(0, -(bareName place).Length, place)
                elif found.Success then
                    Some(found.Index + 1, -(bareName place).Length, place)
                else
                    None)
            |> List.sort
            |> List.tryHead

        clauses |> List.tryPick inClause |> Option.map (fun (_, _, place) -> place)

    /// The beat waiting at the place of the cast or of the world that its own words put it at (#551), when the plan gives
    /// it none. A place that only the world has gets a cast entry, returned to be added.
    let placedByWords (world: World) (page: int) (cast: CastEntry list) (beat: Beat) : Beat * CastEntry list =
        let castPlaces = cast |> List.filter (fun entry -> entry.Kind = CastPlace)
        let worldPlaces = world.Locations.Values |> Seq.toList

        let named =
            if (placeNeed cast beat).IsSome then
                None
            else
                placeByWords
                    ((worldPlaces |> List.map _.Name) @ (castPlaces |> List.map _.Name)
                     |> List.distinctBy (bareName >> _.ToLowerInvariant()))
                    beat.What

        let withNeed (entry: CastEntry) =
            { beat with
                Needs = beat.Needs @ [ entry.Key ] }

        match named with
        | None -> beat, []
        | Some name ->
            let location = worldPlaces |> List.tryFind (fun place -> place.Name = name)

            let held =
                castPlaces
                |> List.tryFind (fun entry ->
                    sameName (bareName entry.Name) (bareName name)
                    || (location.IsSome && entityOf entry = (location |> Option.map (_.Id >> Location))))

            match held, location with
            | Some entry, _ -> withNeed entry, []
            | None, Some place ->
                let entry =
                    { Key = Seq.head (castKeys "k" cast)
                      Kind = CastPlace
                      Name = place.Name
                      Role = tidy place.Description
                      Wants = None
                      Bound = Some(Location place.Id, page)
                      Safe = false
                      // Nobody was asked about these.
                      Hub = None
                      Pronouns = None }

                withNeed entry, [ entry ]
            | None, None -> beat, []

    /// The places of the current act's waiting events that are not made yet (#469, every act #551): the map has them
    /// from the act's start.
    let unmadePlaces (world: World) : CastEntry list =
        match world.Arc |> Option.bind (fun arc -> current arc |> Option.map (fun act -> arc, act)) with
        | Some(arc, act) when arc.Closed.IsNone ->
            beatsOf act.Number arc
            |> List.filter waiting
            |> List.choose (placeNeed arc.Cast)
            |> List.distinctBy _.Key
            |> List.filter (fun entry -> entry.Bound.IsNone)
        | _ -> []

    /// The current act's waiting beats in the order they may come: the smaller ones, then the turning point, which
    /// waits until `nodesForTurn` of the smaller ones have happened, or until none of them is left.
    let private comingBeats (world: World) (arc: Arc) : Beat list =
        match current arc with
        | None -> []
        // The act's great moment waits for a deed: nothing smaller comes beside it.
        | Some act when world.Moment |> Option.exists (fun moment -> moment.Act = act.Number) -> []
        | Some act ->
            let beats = beatsOf act.Number arc
            let smaller = beats |> List.filter (fun beat -> not beat.Turn)
            let waitingSmaller = smaller |> List.filter waiting
            // A lost one counts as told: it can happen no more.
            let over = smaller.Length - waitingSmaller.Length
            let turns = beats |> List.filter (fun beat -> beat.Turn && waiting beat)

            if over >= nodesForTurn world act || waitingSmaller.IsEmpty then
                waitingSmaller @ turns
            else
                waitingSmaller

    /// The beats that wait where the party stands, in the order they may come. None while a side story is served, or once
    /// the book is closed.
    /// One that still lacks what the heroes must bring (`Beat.Waits`) is not among them.
    let atParty (world: World) : Beat list =
        match world.Arc with
        | Some arc when arc.Closed.IsNone && world.Serving.IsNone && not (closing world) ->
            let brought (beat: Beat) =
                beat.Waits
                |> Option.defaultValue []
                |> List.forall (fun key -> tryCast key arc |> Option.exists (present world))

            comingBeats world arc |> List.filter (fun beat -> isMetHere world arc beat && brought beat)
        | _ -> []

    /// The places that count as the open moment's: where the party stood when it was told, and what that is a part of.
    let private momentPlaces (world: World) (moment: OpenMoment) : LocationId list =
        moment.Place
        :: [ for KeyValue((part, whole), isPart) in world.Parts do
                 if isPart && part = moment.Place then
                     whole ]

    /// The party stands where the moment was told, or in the next room of the same place: that is not leaving.
    let isAtMoment (world: World) (moment: OpenMoment) = momentPlaces world moment |> List.exists (World.isAt world)

    /// The places where an event waits and of which the party's place may be a part (#560), not asked about yet, with the
    /// page that made the party's place: made out of that place or out of a part of it, or with its name in its own.
    let mayHoldParty (world: World) (pages: Page list) : (LocationId list * Page) option =
        let here = world.PartyLocation

        let maker =
            pages
            |> List.tryFind (fun page ->
                page.Number > 0
                && page.Events
                   |> List.exists (function
                       | LocationCreated made -> made.Id = here
                       | _ -> false))

        match world.Arc, maker, world.Locations.TryFind here with
        | Some arc, Some page, Some location when
            world.Combat.IsNone
            && world.Serving.IsNone
            && not (World.isRoadside world here)
            && not (arc.Cast |> List.exists (fun entry -> entityOf entry = Some(Location here)))
            ->
            // A page joins a new place to one that is there, by its first way out.
            let joint = location.Exits |> List.tryHead |> Option.map _.To

            let mayHold (place: LocationId) =
                joint = Some place
                || joint |> Option.exists (fun joint -> world.Parts.TryFind(joint, place) = Some true)
                || repeats (bareName (World.placeName world place)) location.Name

            (world.Moment |> Option.map (momentPlaces world) |> Option.defaultValue [])
            @ (comingBeats world arc |> List.choose (placeOf arc))
            |> List.distinct
            |> List.filter (fun place ->
                place <> here
                && world.Locations.ContainsKey place
                && not (world.Parts.ContainsKey(here, place))
                && mayHold place)
            |> function
                | [] -> None
                | places -> Some(places, page)
        | _ -> None

    /// The event of the current act that the party can be told of next (#469), with its place: one whose lead it has
    /// earned and has no way to, then the one the story leans toward, then any other that waits, and the turning point
    /// when no smaller one waits. Never one at the party's own place, nor one it has been told the way to. `mayName`:
    /// may the players be given this place's name?
    let wayToTell (mayName: CastEntry -> bool) (world: World) : (Beat * CastEntry) option =
        match world.Arc with
        | Some arc when arc.Closed.IsNone && world.Serving.IsNone && (current arc).IsSome ->
            let beats = beatsOf (current arc).Value.Number arc
            let waits = beats |> List.filter waiting |> List.sortBy _.Turn
            let smaller = waits |> List.filter (fun beat -> not beat.Turn)

            // Told once: two events of an act may wait at one place. A telling is spent once its own event is over, so
            // that the way to the next one there can be told again (#288).
            let toldOf =
                waits
                |> List.filter (fun beat -> world.WaysFound.Contains beat.Key)
                |> List.choose (placeNeed arc.Cast >> Option.map _.Key)

            (smaller |> List.filter _.Opened.IsSome)
            // They have stood where the last moment waits, so they know the way.
            @ Option.toList (mainAim world |> Option.filter waiting)
            @ (if smaller.IsEmpty then waits else smaller)
            |> List.tryPick (fun beat ->
                match placeNeed arc.Cast beat with
                | Some own when
                    not (List.contains own.Key toldOf)
                    && not (isMetHere world arc beat)
                    && not (isCutOff world arc beat)
                    && mayName own
                    ->
                    Some(beat, own)
                | _ -> None)
        | _ -> None

    /// The name the arc gave a beat's place.
    let private placeName (arc: Arc) (beat: Beat) : string option =
        beat.Needs
        |> List.tryPick (fun key ->
            tryCast key arc |> Option.filter (fun entry -> entry.Kind = CastPlace) |> Option.map _.Name)

    /// Another waiting beat of the act that waits at another place, for this one to point to: a smaller beat before the
    /// turning point.
    let nextFrom (world: World) (beat: Beat) : Beat option =
        match world.Arc with
        | None -> None
        | Some arc ->
            let here = world.Locations.TryFind world.PartyLocation |> Option.map _.Name

            // The act's turning point ends it: the way then leads into the next one, and nothing comes of what the
            // old one left.
            let number = current arc |> Option.map _.Number |> Option.defaultValue beat.Act

            beatsOf number arc
            |> List.sortBy _.Turn
            |> List.filter (fun other ->
                other.Key <> beat.Key
                && waiting other
                && not (isCutOff world arc other)
                && not (isMetHere world arc other))
            |> List.tryFind (fun other -> placeName arc other |> Option.exists (fun name -> Some name <> here))

    /// What a page that is given an event records (#469): it has happened, and who came in with it is there and seen (#560),
    /// whatever became of them on the page. `noted`: the world that the page's note was written from; `world`: after its ops.
    let givenTo (noted: World) (world: World) (arc: Arc) (page: int) (beat: Beat) : Event list =
        [ for person in comesIn noted arc beat do
              let now = world.Characters[person.Id]

              if now.Location = person.Location then
                  for one in now :: World.followers world now do
                      CharacterMoved(one.Id, world.PartyLocation)

              if now.Tags.Contains "hidden" then
                  TagRemoved(EntityRef.Character person.Id, "hidden") ]
        @ BeatGiven(beat.Key, page) :: reached arc page beat

    /// A beat of the main arc that waits at a place: a page there is given it, and it happens no other way (#469).
    let waitsAtPlace (world: World) (beat: Beat) =
        world.Serving.IsNone && world.Arc |> Option.exists (fun arc -> (placeOf arc beat).IsSome)

    /// The people a beat needs whom a page has named and who live elsewhere: the event waits for them. The dead are not
    /// waited for (their beat is lost and revised), and nor is one whom no page has named: nobody knows where they are, nor one on
    /// another map.
    let awaited (world: World) (pages: Page list) (beat: Beat) : CastEntry list =
        match world.Arc with
        | None -> []
        | Some arc ->
            let coming = comesIn world arc beat |> List.map _.Id

            beat.Needs
            |> List.choose (fun key -> tryCast key arc)
            |> List.filter (fun entry ->
                match entityOf entry with
                | Some(Character id) when not (List.contains id coming) ->
                    World.tryCharacter id world
                    |> Option.exists (fun character ->
                        character.Life <> Dead
                        && character.Location <> world.PartyLocation
                        // On another map (#365) they would be a march of days away.
                        && World.isSameLand world character.Location world.PartyLocation
                        && pages
                           |> List.exists (fun page ->
                               page.Narration.Contains(character.Name, StringComparison.OrdinalIgnoreCase)))
                | _ -> false)

    /// Words of three letters or more, without a plural s, and without those that any sentence has.
    let private contentWords (text: string) : Set<string> =
        System.Text.RegularExpressions.Regex.Matches(text.ToLowerInvariant(), "[a-z]+")
        |> Seq.map _.Value
        |> Seq.filter (fun word ->
            word.Length > 2
            && not (
                List.contains
                    word
                    [ "the"
                      "and"
                      "its"
                      "are"
                      "his"
                      "her"
                      "their"
                      "they"
                      "she"
                      "near"
                      "into"
                      "over"
                      "under"
                      "above"
                      "below"
                      "while"
                      "through"
                      "for"
                      "that"
                      "this"
                      "who"
                      "whose"
                      "with"
                      "from"
                      "one"
                      "two" ]
            ))
        |> Seq.map _.TrimEnd('s')
        |> Set.ofSeq

    /// Whether a page's beat took up the event it was given (#469); one it did not take up has not happened and waits.
    /// Read by words alone: of the event's words that neither the place's name nor the page before has, the beat has one
    /// in five or more. Chosen on 30 pages that readers had judged (docs/design/event-given-once.md).
    let takenUp (arc: Arc) (beat: Beat) (before: string) (told: string) : bool =
        let place = placeName arc beat |> Option.defaultValue ""
        let own = contentWords beat.What - contentWords place - contentWords before
        own.IsEmpty || 5 * (Set.intersect own (contentWords told)).Count >= own.Count

    /// An earned truth as the writers and the questions read it: a placed beat's lead with the name of its place, which
    /// few leads say themselves (#469).
    let withPlace (world: World) (truth: string) : string =
        world.Arc
        |> Option.bind (fun arc ->
            arc.Beats |> List.tryFind (fun beat -> beat.Lead = truth) |> Option.bind (placeName arc))
        |> Option.filter (fun name -> not (truth.Contains(name, System.StringComparison.OrdinalIgnoreCase)))
        |> Option.map (fun name -> $"{truth} It points to {name}.")
        |> Option.defaultValue truth

    /// The beat that the page after `page` may tell: it was found due after that page, still waits, and the party has
    /// not moved.
    let dueOn (world: World) (page: int) : Beat option =
        match world.Due with
        | Some(key, found) when found = page -> atParty world |> List.tryFind (fun beat -> beat.Key = key)
        | _ -> None

    /// Waiting beats of unended acts that lean on a cast entry who is dead or destroyed (§8, beat lost).
    let lost (world: World) : Beat list =
        match world.Arc with
        | None -> []
        | Some arc ->
            arc.Beats
            |> List.filter (fun beat ->
                waiting beat
                && tryAct beat.Act arc |> Option.exists (fun act -> act.Ended.IsNone)
                && beat.Needs |> List.exists (fun key -> tryCast key arc |> Option.exists (gone world)))

    /// The notebook clock made of an act's front (its name is the front's name).
    let clockOf (notebook: DmNotebook) (front: Front) =
        notebook.Clocks |> List.tryFind (fun clock -> clock.Name = front.Name)

    /// The act's front has stopped (§8): its owner died.
    let private frontStopped (world: World) (act: Act) =
        clockOf world.Notebook act.Front |> Option.exists _.Stopped
        || (match world.Arc, act.Front.Owner with
            | Some arc, Some owner -> tryCast owner arc |> Option.exists (gone world)
            | _ -> false)

    // ---------- After a page: drift, the push, tension, callbacks ----------

    /// The arc events of a page: its own (the opening's draft) and the plot step's.
    let eventsOf (page: Page) =
        page.Events @ (page.Arced |> Option.defaultValue [])
        |> List.filter (fun event ->
            match event with
            | ArcDrafted _
            | ActDetailed _
            | ActBegan _
            | ActEnded _
            | BookClosed _
            | BeatOpened _
            | BeatPushed _
            | BeatReached _
            | BeatGone _
            | CastBound _
            | MomentFaced _
            | ArcEdited _
            | ArcRevised _ -> true
            | _ -> false)

    /// The page moved this story on (`story`: a side quest, or None for the main arc): one of its clues found, a beat
    /// opened or reached, an act begun, a cast entry bound, a side quest drafted. `world`: after the page.
    let private progressed (world: World) (page: Page) (story: SideKey option) =
        let owner (owns: SideQuest -> bool) = world.Sides |> List.tryFind owns |> Option.map _.Key

        let ofBeat (key: BeatKey) = owner (fun side -> side.Beats |> List.exists (fun beat -> beat.Key = key))
        let ofCast (key: CastKey) = owner (fun side -> side.Cast |> List.exists (fun entry -> entry.Key = key))

        let moved =
            Evolve.pageEvents page
            |> List.exists (fun event ->
                match event with
                | ActBegan _
                | MomentFaced _ -> story.IsNone
                | SideQuestDrafted side -> story = Some side.Key
                | BeatOpened(key, _)
                | BeatPushed(key, _)
                | BeatReached(key, _) -> ofBeat key = story
                | CastBound(key, _, _) -> ofCast key = story
                | _ -> false)

        let beats =
            match story with
            | None -> world.Arc |> Option.map _.Beats |> Option.defaultValue []
            | Some key -> world.Sides |> List.filter (fun side -> side.Key = key) |> List.collect _.Beats

        let clueFound =
            beats
            |> List.exists (fun beat ->
                secretOf world.Notebook beat
                |> Option.exists (fun secret ->
                    secret.Clues |> List.exists (fun clue -> clue.FoundOn = Some page.Number)))

        moved || clueFound

    /// The turn pages, each with the world after it and the story it served. A side quest that ended on its page served
    /// it, though the main arc is served from then on.
    let private turnPages (pages: Page list) : (Page * World * SideKey option) list =
        pages
        |> List.mapFold
            (fun (before: World) page ->
                let after = Evolve.fold before (Evolve.pageEvents page)

                let over =
                    after.Sides |> List.exists (fun side -> Some side.Key = before.Serving && side.Stage.IsSideEnded)

                (page, after, (if over then before.Serving else after.Serving)), after)
            Evolve.empty
        |> fst
        |> List.filter (fun (page, _, _) -> page.Number > 0 && page.Round.IsNone)

    let private pressing (pages: Page list) = turnPages pages |> List.filter (fun (_, world, _) -> not (isSafe world))

    /// Turn pages outside safe places in a row, at the end of `pages`, on which the story now served did not move (§8,
    /// drift). A page in a safe place neither adds to the run nor breaks it; one that served another story does not add,
    /// but a beat of this one that happened on it breaks the run; a round page does not count. 0 with no arc.
    let drift (pages: Page list) =
        let story = (Evolve.ofPages pages).Serving

        pressing pages
        |> List.rev
        |> List.filter (fun (_, world, _) -> world.Arc.IsSome)
        |> List.takeWhile (fun (page, world, _) -> not (progressed world page story))
        |> List.filter (fun (_, _, served) -> served = story)
        |> List.length

    /// Whose page the last one was.
    type Served =
        | Serves of SideKey option
        /// More than one story is here: a side quest, or None for the main arc.
        | Unsure of SideKey option list

    /// Which story the last of `pages` (a turn page) served, before that is on it (#272 §3, §4): the one that is here,
    /// else the one before it. But a side quest served `driftAfter` turn pages in a row outside safe places, with nothing
    /// of it here and no progress, is set aside: the main arc goes on, and the side quest comes back when it is here.
    let serves (pages: Page list) : Served =
        let world = Evolve.ofPages pages
        let isHere (world: World) (story: SideKey option) = threadOf world story |> Option.exists (isHere world)

        let stories =
            [ for side in world.Sides do
                  if not side.Stage.IsSideEnded then
                      Some side.Key
              None ]

        match stories |> List.filter (isHere world), world.Serving with
        | [ story ], _ -> Serves story
        | _ :: _ as several, _ -> Unsure several
        | [], None -> Serves None
        | [], story ->
            let away =
                turnPages pages
                |> List.rev
                |> List.takeWhile (fun (page, world, served) ->
                    served = story && not (isHere world story) && not (progressed world page story))
                |> List.filter (fun (_, world, _) -> not (isSafe world))
                |> List.length

            Serves(if away >= driftAfter then None else story)

    /// Turn pages outside safe places an opened beat waits for its cast before it comes to the party (smoke runs, 17 Dec:
    /// opened beats waited at a place the party never went, and the drift push at twice `driftAfter` never came
    /// within 24 pages). The proactive node of node-based design (§2), triggered by code.
    let openWait = 4

    /// The aim beat, opened and not yet pushed, that has waited `openWait` turn pages outside safe places since it
    /// opened without its line being due: it now comes to the party. Never while `waits`.
    let comesHome (pages: Page list) : Beat option =
        let now = Evolve.ofPages pages

        match List.tryLast pages with
        | Some last when last.Number > 0 && last.Round.IsNone && not (waits now) ->
            match aim now with
            | Some beat when beat.Pushed.IsNone && (nextTurn now).IsNone ->
                match beat.Opened with
                | Some opened ->
                    let waited =
                        pressing pages
                        |> List.filter (fun (page, _, served) -> page.Number > opened && served = now.Serving)
                        |> List.length

                    if waited >= openWait then Some beat else None
                | None -> None
            | _ -> None
        | _ -> None

    type Tension = { Act: int; Of: int; Safe: bool }

    /// Code's tension level, for the plotter and the reviser, never the Resolver.
    let tension (world: World) : Tension option =
        world.Arc
        |> Option.bind (fun arc ->
            current arc
            |> Option.map (fun act ->
                { Act = act.Number
                  Of = arc.Acts.Length
                  Safe = isSafe world }))

    /// When the party first met each person or place: the first page after which they were together.
    let met (pages: Page list) : (EntityRef * int) list =
        List.zip pages (Pacing.worldsOf pages)
        |> List.collect (fun (page, world) ->
            [ yield!
                  world.Characters.Values
                  |> Seq.filter (fun who -> who.Kind = NonPlayer && who.Location = world.PartyLocation)
                  |> Seq.map (fun who -> Character who.Id, page.Number)
              yield Location world.PartyLocation, page.Number ])
        |> List.distinctBy fst

    /// The person or place to bring back (§7), on every `callbackEvery`th turn page: a bound cast entry, or someone or
    /// somewhere the party met at least `callbackMet` pages ago, alive, and not with the party in the last
    /// `callbackUnseen` pages, in the land where the party is (#365). The first by when they were met. None on other pages.
    let callback (pages: Page list) : (string * string) option =
        let turnPages = pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone)

        if turnPages.IsEmpty || turnPages.Length % callbackEvery <> 0 then
            None
        else
            let worlds = Pacing.worldsOf pages
            let now = List.last worlds
            let number = (List.last pages).Number

            let recent =
                List.zip pages worlds |> List.filter (fun (page, _) -> number - page.Number < callbackUnseen)

            let seen (world: World) (entity: EntityRef) =
                match entity with
                | Character id ->
                    World.tryCharacter id world |> Option.exists (fun who -> who.Location = world.PartyLocation)
                | Location id -> world.PartyLocation = id
                | _ -> false

            let castFirst =
                match now.Arc with
                | Some arc -> arc.Cast |> List.choose entityOf |> Set.ofList
                | None -> Set.empty

            let alive (entity: EntityRef) =
                match entity with
                | Character id -> World.tryCharacter id now |> Option.exists (fun who -> who.Life <> Dead)
                | Location id -> now.Locations.ContainsKey id
                | _ -> false

            let describe (entity: EntityRef) =
                match entity with
                | Character id -> World.tryCharacter id now |> Option.map (fun who -> who.Name, who.Concept)
                | Location id -> World.tryLocation id now |> Option.map (fun place -> place.Name, place.Description)
                | _ -> None

            met pages
            |> List.filter (fun (entity, first) ->
                number - first >= callbackMet
                && alive entity
                && World.whereIs now entity |> Option.exists (World.isSameLand now now.PartyLocation)
                && not (recent |> List.exists (fun (_, world) -> seen world entity)))
            |> List.sortBy (fun (entity, first) -> (if castFirst.Contains entity then 0 else 1), first)
            |> List.tryPick (fst >> describe)

    // ---------- The notebook, fed from the arc (§7) ----------

    /// A route's notebook clue, once its site is bound (or anywhere).
    let private clueOf (world: World) (cast: CastEntry list) (route: Route) : Clue option =
        let site =
            match route.Via with
            | None -> Some(Anywhere "")
            | Some key -> entriesOf cast [ key ] |> List.tryPick (siteOf world)

        site
        |> Option.map (fun site ->
            { Text = route.Text
              Site = site
              FoundOn = None })

    /// The notebook with the arc's parts in it, after a page (§7): the aim beat as a secret (its truth the lead, its
    /// clues the routes whose site is bound or anywhere; a route bound later joins it), and the current act's front as
    /// a clock, owned by the front's owner once bound, or by who took a dead owner's place. Each takes one of the notebook's
    /// slots, and waits while none is free; the fronts of ended acts, which stand until their owners die (#339), take none. `pushed`: the aim's unfound clues can turn up anywhere (drift, §7).
    let feed (world: World) (pushed: bool) (notebook: DmNotebook) : DmNotebook =
        match world.Arc with
        | None -> notebook
        | Some arc ->
            // An act in another land begins with its signs only once the party is there (#365).
            let isAbroad = World.isAbroad world

            let withSecret =
                match serving world with
                | Some thread when isAbroad && thread.Side.IsNone -> notebook
                | Some({ Aim = Some beat } as thread) when beat.Opened.IsNone ->
                    let clues = beat.Routes |> List.choose (clueOf world thread.Cast)

                    let clues =
                        if pushed then
                            beat.Routes
                            |> List.map (fun route ->
                                { Text = route.Text
                                  Site = Anywhere ""
                                  FoundOn = None })
                        else
                            clues

                    match secretOf notebook beat with
                    | Some secret when Notebook.earned secret -> notebook
                    | Some secret ->
                        let kept =
                            secret.Clues
                            |> List.map (fun clue ->
                                if pushed && clue.FoundOn.IsNone then { clue with Site = Anywhere "" } else clue)

                        let added =
                            clues
                            |> List.filter (fun clue -> not (kept |> List.exists (fun held -> held.Text = clue.Text)))

                        let updated =
                            { secret with
                                Clues = kept @ added |> List.truncate Notebook.maxClues }

                        { notebook with
                            Secrets =
                                notebook.Secrets
                                |> List.map (fun held -> if held.Truth = secret.Truth then updated else held) }
                    // Not before it has enough clues on offer to be earned (smoke run, 17 Dec: a secret with one sited
                    // clue was earned by that one); the unbound route sites are due meanwhile.
                    | None when
                        (Notebook.openSecrets (World.parked world) notebook).Length < Notebook.maxOpenSecrets
                        && clues.Length >= Notebook.cluesToEarn
                        ->
                        { notebook with
                            Secrets =
                                notebook.Secrets
                                @ [ { Truth = beat.Lead
                                      Clues = clues |> List.truncate Notebook.maxClues
                                      EarnedOn = None
                                      ToldOn = None } ] }
                    | None -> notebook
                | _ -> notebook

            match current arc with
            | None -> withSecret
            | Some _ when isAbroad -> withSecret
            | Some act ->
                let owner =
                    act.Front.Owner
                    |> Option.bind (fun key -> tryCast key arc)
                    |> Option.bind entityOf
                    |> Option.bind (fun entity ->
                        match entity with
                        | Character id -> Some id
                        | _ -> None)

                let endedFronts = arc.Acts |> List.filter _.Ended.IsSome |> List.map _.Front.Name |> Set.ofList

                let running =
                    Notebook.runningClocks withSecret
                    |> List.filter (fun (_, clock) -> not (endedFronts.Contains clock.Name))

                match clockOf withSecret act.Front with
                | Some clock when
                    owner.IsSome
                    && (if clock.Stopped then clock.Owner <> owner else clock.Owner.IsNone && Notebook.running clock)
                    ->
                    { withSecret with
                        Clocks =
                            withSecret.Clocks
                            |> List.map (fun held ->
                                if held.Name = clock.Name then
                                    { held with
                                        Owner = owner
                                        Stopped = false }
                                else
                                    held)
                        Agendas =
                            match owner with
                            | Some id when act.Front.Wants <> "" -> withSecret.Agendas.Add(id, act.Front.Wants)
                            | _ -> withSecret.Agendas }
                | Some _ -> withSecret
                | None when running.Length < Notebook.maxRunningClocks ->
                    { withSecret with
                        Clocks =
                            withSecret.Clocks
                            @ [ { Name = act.Front.Name
                                  Owner = owner
                                  Steps = act.Front.Steps
                                  Filled = 0
                                  Stopped = false } ]
                        Agendas =
                            match owner with
                            | Some id when act.Front.Wants <> "" -> withSecret.Agendas.Add(id, act.Front.Wants)
                            | _ -> withSecret.Agendas }
                | None -> withSecret

    /// The aim beat to open after a page (§7): its secret was earned, or the push brought it to the party.
    let toOpen (world: World) (pushedHome: bool) : Beat option =
        aim world
        |> Option.filter (fun beat ->
            beat.Opened.IsNone && (pushedHome || secretOf world.Notebook beat |> Option.exists Notebook.earned))

    // ---------- Revisions (§8) ----------

    /// An edit that would change what a campaign file has written (#576, docs/design/campaign-file.md): its events, their acts,
    /// its line and question, and who owns a danger stand as they are. Clues may be added, and only what is lost for good
    /// goes to somebody else: an event with what it needs dead or destroyed, a danger with its owner dead.
    let private againstFile (world: World) (arc: Arc) (edit: ArcEdit) =
        let isGone key = tryCast key arc |> Option.exists (gone world)

        let isLost (key: BeatKey) = tryBeat key arc |> Option.exists _.Lost.IsSome

        fromFile arc
        && (match edit with
            | AddRoute _
            | AddCast _
            // Only ever in place of a lost big event (`refusal`).
            | MakeTurn _ -> false
            | RewordBeat(key, _) -> not (isLost key)
            | RecastBeat(key, from, _)
            | HandBeat(key, from, _) ->
                not (isLost key && isGone from && tryBeat key arc |> Option.exists (_.Needs >> List.contains from))
            | NewFrontOwner(number, _) -> not (tryAct number arc |> Option.bind _.Front.Owner |> Option.exists isGone)
            | ReplaceCast _
            | MoveBeat _
            | AddBeat _
            | RewordThroughline _ -> true)

    // A key that the reviser copied from its request and `unkey` knows no name for.
    let private strayKey = Regex(@"\[[a-z]\d+\]", RegexOptions.IgnoreCase)

    /// The reviser's own words in an edit.
    let private wordsOf (edit: ArcEdit) =
        match edit with
        | AddRoute(_, route) -> [ route.Text ]
        | RewordBeat(_, what) -> [ what ]
        | AddBeat beat -> [ beat.What; beat.Lead ]
        | ReplaceCast(_, name, role, wants) -> [ name; role; yield! Option.toList wants ]
        | RewordThroughline(throughline, ending) -> [ throughline; ending ]
        | RecastBeat _
        | HandBeat _
        | MoveBeat _
        | NewFrontOwner _
        | MakeTurn _
        | AddCast _ -> []

    /// Why Core refuses an edit, or None when it is allowed. `world` holds the arc before the edit; `cause` decides
    /// which edits are allowed at all.
    let refusal (world: World) (cause: Revision) (edit: ArcEdit) : string option =
        match world.Arc with
        | None -> Some "there is no arc"
        | Some arc when againstFile world arc edit -> Some "the campaign file's own words stand"
        | Some _ when wordsOf edit |> List.exists strayKey.IsMatch -> Some "a key of the request is in its words"
        | Some arc ->
            let currentNumber = current arc |> Option.map _.Number |> Option.defaultValue arc.Acts.Length
            let actBreak = cause.IsActBreak

            let editableIf (mayBeLost: bool) (key: BeatKey) =
                match tryBeat key arc with
                | None -> Some $"there is no beat {beatKey key}"
                | Some beat when beat.Reached.IsSome -> Some $"{beatKey key} has happened"
                | Some beat when beat.Lost.IsSome && not mayBeLost -> Some $"{beatKey key} is lost"
                | Some beat when beat.Act < currentNumber -> Some $"{beatKey key} is in an ended act"
                | Some _ -> None

            let editable = editableIf false

            let usable (key: CastKey) =
                match tryCast key arc with
                | None -> Some $"there is no cast entry {castKey key}"
                | Some entry when gone world entry -> Some $"{entry.Name} is dead or destroyed"
                | Some _ -> None

            match edit with
            | RecastBeat(beat, from, toward)
            | HandBeat(beat, from, toward) ->
                // A campaign file's lost beat may be given to somebody else (#515): the file's acts may have no other to go on with.
                editableIf (fromFile arc) beat
                |> Option.orElse (usable toward)
                |> Option.orElse (
                    if
                        tryBeat beat arc
                        |> Option.exists (fun held ->
                            List.contains from held.Needs
                            || held.Routes |> List.exists (fun route -> route.Via = Some from))
                    then
                        None
                    else
                        Some $"{beatKey beat} does not lean on {castKey from}"
                )
            | ReplaceCast(key, name, role, _) ->
                match tryCast key arc with
                | None -> Some $"there is no cast entry {castKey key}"
                | Some entry when entry.Bound.IsSome -> Some $"{entry.Name} has been met on a page"
                // Nothing binds one whose name differs a little ("The Oriel"), but their role is known by the old name (#505).
                | Some entry when
                    world.Characters.Values |> Seq.exists (fun person -> Names.answersTo world person entry.Name)
                    ->
                    Some $"{entry.Name} has been met on a page"
                | Some _ when tidy name = "" || tidy role = "" -> Some "a cast entry needs a name and a role"
                | Some _ when partyMember world name -> Some $"{name} is a party member"
                | Some _ -> None
            | NewFrontOwner(number, owner) ->
                if number < currentNumber then
                    Some $"act {number} has ended"
                else
                    owner
                    |> Option.bind (fun key ->
                        usable key
                        |> Option.orElse (
                            match tryCast key arc with
                            | Some entry when not (canAct entry.Kind) ->
                                Some $"{entry.Name} is not a person or a creature"
                            // A companion was cast before they joined (#224).
                            | Some entry when
                                world.Party |> List.exists (fun id -> entityOf entry = Some(Character id))
                                ->
                                Some $"{entry.Name} is a party member"
                            | _ -> None
                        ))
            | AddRoute(beat, route) ->
                editable beat
                |> Option.orElse (route.Via |> Option.bind usable)
                |> Option.orElse (if tidy route.Text = "" then Some "a route needs words" else None)
            | RewordBeat(beat, what) ->
                // A campaign file's lost beat may be reworded before it is given to somebody else (#515).
                editableIf (fromFile arc) beat
                |> Option.orElse (
                    if tidy what = "" then Some "a beat needs words"
                    elif what.Trim().Length > maxWhat then Some $"a beat is at most {maxWhat} characters"
                    else None
                )
            | MoveBeat(beat, number) ->
                editable beat
                |> Option.orElse (
                    if number < currentNumber then Some $"act {number} has ended"
                    elif tryAct number arc |> Option.isNone then Some $"there is no act {number}"
                    else None
                )
            | AddBeat beat ->
                if not actBreak then Some "a beat is added only at an act break"
                elif tryBeat beat.Key arc |> Option.isSome then Some $"{beatKey beat.Key} exists"
                elif beat.Act < currentNumber then Some $"act {beat.Act} has ended"
                elif tidy beat.Lead = "" then Some "a beat needs a lead: without one nobody could learn of it"
                else beat.Needs |> List.tryPick usable
            | RewordThroughline(throughline, ending) ->
                if not actBreak then Some "the throughline changes only at an act break"
                elif tidy throughline = "" || tidy ending = "" then Some "the throughline needs words"
                else None
            | MakeTurn beat ->
                editable beat
                |> Option.orElse (
                    match tryBeat beat arc with
                    | Some held when held.Turn -> Some $"{beatKey beat} is already a turning point"
                    | Some held when (turnOf held.Act arc |> Option.filter waiting).IsSome ->
                        Some $"act {held.Act} still has a turning point"
                    | _ -> None
                )
            | AddCast entry ->
                if tryCast entry.Key arc |> Option.isSome then
                    Some $"{castKey entry.Key} exists"
                elif arc.Cast |> List.exists (fun held -> sameName held.Name entry.Name) then
                    Some $"{entry.Name} is already cast"
                elif partyMember world entry.Name then
                    Some $"{entry.Name} is a party member"
                else
                    // Code binds a new entry made from a world id (`editsOf`); it must be something the arc does not
                    // cast yet, still there.
                    match entityOf entry with
                    | Some entity when arc.Cast |> List.exists (fun held -> entityOf held = Some entity) ->
                        Some $"{entry.Name} is already cast"
                    | Some _ when gone world entry -> Some $"{entry.Name} is dead or destroyed"
                    | _ -> None

    /// The edits Core keeps, in order: each allowed one applied before the next is judged, at most the trigger's cap
    /// (an `AddCast` does not count), and none that leaves the arc breaking its own rules (`problems`, read only for
    /// what the edit could have changed: a problem that was there before does not refuse it). Refused edits are
    /// dropped; the others stand.
    let kept (world: World) (cause: Revision) (edits: ArcEdit list) : ArcEdit list * (ArcEdit * string) list =
        let folder (world: World, keep: ArcEdit list, refused: (ArcEdit * string) list) (edit: ArcEdit) =
            let counted = keep |> List.filter (fun held -> not held.IsAddCast) |> List.length

            let refuse reason = world, keep, refused @ [ edit, reason ]

            if not edit.IsAddCast && counted >= editCap cause then
                refuse $"more than {editCap cause} edits"
            else
                match refusal world cause edit with
                | Some reason -> refuse reason
                | None ->
                    match world.Arc with
                    | None -> refuse "there is no arc"
                    | Some arc ->
                        let after = Evolve.applyEdit edit arc
                        let before = problems arc |> Set.ofList
                        // An edit may leave an unused cast entry for the next edit (AddCast first); the final check is
                        // `settled`.
                        let fresh =
                            problems after
                            |> List.filter (fun problem -> not (before.Contains problem))
                            |> List.filter (fun problem -> not (problem.EndsWith "but nothing uses them"))

                        match fresh with
                        | [] -> { world with Arc = Some after }, keep @ [ edit ], refused
                        | problem :: _ -> refuse problem

        let _, keep, refused = edits |> List.fold folder (world, [], [])
        // A new entry that no kept edit uses is dropped.
        let world' =
            keep
            |> List.fold
                (fun (world: World) edit ->
                    { world with
                        Arc = world.Arc |> Option.map (Evolve.applyEdit edit) })
                world

        let unusedNew =
            match world'.Arc with
            | Some arc ->
                let unused = problems arc |> Set.ofList

                keep
                |> List.filter (fun edit ->
                    match edit with
                    | AddCast entry -> unused.Contains $"{entry.Name} is in the cast but nothing uses them"
                    | _ -> false)
            | None -> []

        keep |> List.filter (fun edit -> not (List.contains edit unusedNew)), refused

    /// A reference from the reviser to a cast entry: a cast key, or the id of a non-player, place or thing in the
    /// world (a new entry, bound at once, made with an `AddCast` before the edit that uses it).
    let private referTo (world: World) (page: int) (arc: Arc) (added: CastEntry list) (reference: string) =
        let cast = arc.Cast @ added

        match cast |> List.tryFind (fun entry -> castKey entry.Key = reference) with
        | Some entry -> Some(entry.Key, None)
        | None ->
            let entity =
                match World.tryCharacter (CharacterId reference) world with
                | Some character when character.Kind = NonPlayer && not (World.isAway world character) ->
                    Some(Character character.Id, character.Name, character.Concept, CastPerson)
                | _ ->
                    match World.tryLocation (LocationId reference) world with
                    | Some place -> Some(Location place.Id, place.Name, place.Description, CastPlace)
                    | None ->
                        World.tryItem (ItemId reference) world
                        |> Option.map (fun item -> Item item.Id, item.Name, item.Description, CastThing)

            entity
            |> Option.map (fun (entity, name, role, kind) ->
                match cast |> List.tryFind (fun entry -> entityOf entry = Some entity) with
                | Some entry -> entry.Key, None
                | None ->
                    let entry =
                        { Key = Seq.head (castKeys "k" cast)
                          Kind = kind
                          Name = name
                          Role =
                            (match tidy role with
                             | "" -> name
                             | line -> line)
                          Wants = None
                          Bound = Some(entity, page)
                          Safe = false
                          Hub = None
                          Pronouns = World.pronounsOf world entity }

                    entry.Key, Some entry)

    /// The reviser's draft as typed edits, in the draft's order, each new cast entry it needs just before it (the
    /// edits still go through `kept`). A reference code cannot read is dropped with its edit. New beats get code's
    /// keys.
    let editsOf (world: World) (page: int) (revision: ArcDraft.Revision) : ArcEdit list =
        match world.Arc with
        | None -> []
        | Some arc ->
            let step
                (added: CastEntry list, edits: ArcEdit list)
                (make: CastEntry list -> (ArcEdit list * CastEntry list) option)
                =
                match make added with
                | Some(made, fresh) -> added @ fresh, edits @ (fresh |> List.map AddCast) @ made
                | None -> added, edits

            let refer added reference =
                referTo world page arc added reference |> Option.map (fun (key, fresh) -> key, Option.toList fresh)

            let beat (key: string) = BeatKey key

            let makers: (CastEntry list -> (ArcEdit list * CastEntry list) option) list =
                [ for reword in revision.Rewords ->
                      fun _ -> Some([ RewordBeat(beat reword.Beat, words world arc.Cast reword.What) ], [])
                  for route in revision.Routes ->
                      fun added ->
                          if sameName route.Via anywhere then
                              Some(
                                  [ AddRoute(
                                        beat route.Beat,
                                        { Text = words world arc.Cast route.Text
                                          Via = None }
                                    ) ],
                                  []
                              )
                          else
                              refer added route.Via
                              |> Option.map (fun (key, fresh) ->
                                  [ AddRoute(
                                        beat route.Beat,
                                        { Text = words world arc.Cast route.Text
                                          Via = Some key }
                                    ) ],
                                  fresh)
                  for recast in revision.Recasts ->
                      fun added ->
                          match arc.Cast |> List.tryFind (fun entry -> castKey entry.Key = recast.From) with
                          | None -> None
                          | Some from ->
                              refer added recast.Toward
                              |> Option.map (fun (toward, fresh) ->
                                  [ RecastBeat(beat recast.Beat, from.Key, toward) ], fresh)
                  for replace in revision.Replacements ->
                      fun _ ->
                          let wants = tidy replace.Wants

                          Some(
                              [ ReplaceCast(
                                    CastKey replace.Cast,
                                    tidy replace.Name,
                                    tidy replace.Role,
                                    (if wants = "" then None else Some wants)
                                ) ],
                              []
                          )
                  for owner in revision.Owners ->
                      fun added ->
                          if sameName owner.Owner nobody then
                              Some([ NewFrontOwner(owner.Act, None) ], [])
                          else
                              refer added owner.Owner
                              |> Option.map (fun (key, fresh) -> [ NewFrontOwner(owner.Act, Some key) ], fresh)
                  for move in revision.Moves -> fun _ -> Some([ MoveBeat(beat move.Beat, move.Act) ], [])
                  for turn in revision.Turns -> fun _ -> Some([ MakeTurn(beat turn) ], [])
                  for drafted in revision.Beats ->
                      fun added ->
                          let needs =
                              drafted.Needs
                              |> List.fold
                                  (fun (keys, fresh) reference ->
                                      match refer (added @ fresh) reference with
                                      | Some(key, made) -> keys @ [ key ], fresh @ made
                                      | None -> keys, fresh)
                                  ([], [])

                          let keyed =
                              { Key = Seq.head (beatKeys drafted.Act arc)
                                Act = drafted.Act
                                What = words world (arc.Cast @ added) drafted.What
                                Lead = words world (arc.Cast @ added) drafted.Lead
                                Turn = false
                                Needs = fst needs
                                Routes = []
                                Opened = None
                                Pushed = None
                                Reached = None
                                Lost = None
                                Waits = None }

                          Some([ AddBeat keyed ], snd needs)
                  for line in revision.Throughline ->
                      fun _ -> Some([ RewordThroughline(tidy line.Throughline, tidy line.Ending) ], []) ]

            // Each new beat takes the next key after the arc's and the ones before it in this draft.
            makers
            |> List.fold step ([], [])
            |> snd
            |> List.mapFold
                (fun (taken: Beat list) edit ->
                    match edit with
                    | AddBeat drafted ->
                        let keyed =
                            { drafted with
                                Key = Seq.head (beatKeys drafted.Act { arc with Beats = taken }) }

                        AddBeat keyed, taken @ [ keyed ]
                    | other -> other, taken)
                arc.Beats
            |> fst

    /// A revision has been made on one of `pages` within the last `revisionGap` turn pages, not counting act breaks.
    let revisedLately (pages: Page list) =
        pages
        |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone)
        |> List.rev
        |> List.truncate revisionGap
        |> List.exists (fun page ->
            eventsOf page
            |> List.exists (fun event ->
                match event with
                // Code's own edits (#486, `NewTurn`) asked the reviser nothing.
                | ArcEdited((MakeTurn _ | HandBeat _), _) -> false
                | ArcEdited(_, cause)
                | ArcRevised(cause, _) -> not cause.IsActBreak
                | _ -> false))

    /// A trigger already answered on one of `pages`: the reviser was asked for it, or an edit with this cause was kept.
    let answered (pages: Page list) (cause: Revision) =
        pages
        |> List.exists (fun page ->
            eventsOf page
            |> List.exists (fun event ->
                match event with
                | ArcEdited((MakeTurn _ | HandBeat _), _) -> false
                | ArcEdited(_, held)
                | ArcRevised(held, _) -> held = cause
                | _ -> false))

    /// The end of an act within the last `revisionGap` pages for which the reviser was never asked: the plot step that ended it was lost, and
    /// code did it alone. Never for a campaign file (#576), nor for the last act.
    let missedBreak (pages: Page list) : Revision option =
        match (Evolve.ofPages pages).Arc, List.tryLast pages with
        | Some arc, Some last when arc.Closed.IsNone && last.Number > 0 && last.Round.IsNone && not (fromFile arc) ->
            arc.Acts
            |> List.tryFind (fun act ->
                act.Number > 1
                && act.Ended.IsNone
                && act.Began |> Option.exists (fun began -> last.Number - began <= revisionGap)
                && not (answered pages (ActBreak(act.Number - 1))))
            |> Option.map (fun act -> ActBreak(act.Number - 1))
        | _ -> None

    /// The revision code calls for after the last of `pages` (§8), if any: a lost beat first, then the current
    /// front stopped, then the other lost beats. At most one that is not an act break in `revisionGap` turn pages; a trigger answered before is not asked
    /// again (a lost turning point is, until it is replaced). An event that only waits is as good as it was (#592).
    let trigger (pages: Page list) : Revision option =
        let world = Evolve.ofPages pages

        match world.Arc, List.tryLast pages with
        | None, _ -> None
        | Some arc, _ when arc.Closed.IsSome -> None
        // The act's great moment waits for a deed: nothing is planned anew under the heroes' hands.
        | _ when world.Moment.IsSome -> None
        // Only after a turn page: never after the opening or a fight round.
        | _, Some last when last.Number = 0 || last.Round.IsSome -> None
        | _, None -> None
        | Some arc, Some _ ->
            let turnLost =
                current arc |> Option.exists (fun act -> (turnOf act.Number arc |> Option.filter waiting).IsNone)

            let lostBeat =
                arc.Beats
                // A campaign file's big event first (#515): the act cannot end until somebody has it, and code makes no other.
                |> List.sortBy (fun beat -> not (fromFile arc && turnLost && beat.Turn))
                |> List.tryFind (fun beat ->
                    beat.Lost.IsSome
                    && tryAct beat.Act arc |> Option.exists (fun act -> act.Ended.IsNone)
                    && (turnLost || not (answered pages (BeatLost beat.Key))))
                |> Option.map (fun beat -> BeatLost beat.Key)

            let front =
                current arc
                |> Option.bind (fun act ->
                    if frontStopped world act && not (answered pages (FrontStopped act.Number)) then
                        Some(FrontStopped act.Number)
                    else
                        None)

            match lostBeat with
            | Some cause when turnLost -> Some cause
            | _ when revisedLately pages -> None
            // After the first lost event, a danger without its owner comes before the others: one death may cost several.
            | _ when arc.Beats |> List.exists (fun beat -> beat.Lost.IsSome && answered pages (BeatLost beat.Key)) ->
                front |> Option.orElse lostBeat
            | _ -> lostBeat |> Option.orElse front
