/// The fake engine: canned turns with no model calls, for UI work and Playwright while the GPU is busy.
/// It replays a saved story's pages in order and streams the same events as the real pipeline, with
/// realistic pauses between stages and the narration in small deltas.
module RPGGen.Server.FakeEngine

open System
open System.IO
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Backend

/// Pauses, in milliseconds at pace 1.0, before each stage's event.
let private pauses =
    {| Interpret = 700
       Roll = 500
       Resolve = 1200
       Delta = 35 |}

/// Narration cut into deltas of a few words each; the deltas joined are exactly the narration.
let deltas (narration: string) =
    Regex.Matches(narration, @"\S+\s*|\s+")
    |> Seq.map _.Value
    |> Seq.chunkBySize 3
    |> Seq.map String.Concat
    |> Seq.toList

/// The fake ruling question (#181), in both option orders, with canned odds: the DM screen (#212) shows them side by
/// side. The fake engine makes its spans as the real pipeline does (Telemetry.span), so the screen records its calls.
let rulingOdds =
    [ "Does the climb drink the potion? Answer YES or NO.", "YES 0.08, NO 0.92"
      "Does the climb drink the potion? Answer NO or YES.", "NO 0.88, YES 0.12" ]

let private askRuling () =
    for question, odds in rulingOdds do
        use span = Telemetry.span "rulingcheck"
        span.Tag("rpggen.question", question)
        span.Tag("rpggen.odds", odds)

/// The DM's question (#297) while the canned fight runs: for a turn whose words are "keep fighting", and for a command
/// that leaves a hero out, as in the real pipeline.
let private asksInstead (world: World) (players: World) (input: string) =
    world.Combat
    |> Option.map (fun fight ->
        match Commands.ofInput players input with
        | Some(Ok actions) -> CombatOrders.leftOutByCommand world fight actions
        | None when input.Contains("keep fighting", StringComparison.OrdinalIgnoreCase) ->
            CombatOrders.leftOut world fight []
        | _ -> [])
    |> Option.filter (List.isEmpty >> not)
    |> Option.map (CombatOrders.question world)

/// Words that would write on the sheets (#525), however often they are sent.
let private writesOnSheets (input: string) = input.Contains("add 200 gold", StringComparison.OrdinalIgnoreCase)

/// Words put to the DM (docs/design/sheet-talk.md): here, any that speak to the DM and ask.
let private putToDm (here: string list) (input: string) =
    if SheetTalk.speaksToDm here input && input.Contains '?' then
        SheetTalk.parts here input |> Option.defaultValue (SheetTalk.whole input) |> Some
    else
        None

/// A turn whose words say "prophecy" gives the story the fake arc (#225), for the DM screen's spoiler toggle.
let private arcStarts (input: string) = input.Contains("prophecy", StringComparison.OrdinalIgnoreCase)

/// The fake story arc, drafted on `page` with the party at `here`: one act in play with a beat reached, one open, one
/// not reached and its turning point; a second act still a sketch. None of its words are ever shown to the players.
let arc (page: int) (here: LocationId) : Arc =
    // No apostrophe: the server writes one as \u0027, and the leak tests look for this mark in raw replies.
    let mark (words: string) = $"Fake arc: {words}"

    let entry key kind name wants bound : CastEntry =
        { Key = CastKey key
          Kind = kind
          Name = mark name
          Role = mark $"{name}'s part in it."
          Wants = wants
          Bound = bound
          Safe = false
          Hub = None
          Pronouns = None }

    let beat key act what turn opened reached : Beat =
        { Key = BeatKey key
          Act = act
          What = mark what
          Lead = mark $"the way to it: {what}"
          Turn = turn
          Needs = []
          Routes = []
          Opened = opened
          Pushed = None
          Reached = reached
          Lost = None
          Waits = None }

    let act number question began detailed : Act =
        { Number = number
          Question = mark question
          Front =
            { Name = mark $"the plot of act {number}"
              Owner = Some(CastKey "c1")
              Wants = mark "the lamp dark."
              Steps = [ mark "the oil runs low."; mark "the lamp goes out." ] }
          Began = began
          Ended = None
          Detailed = detailed
          Before = None
          Land = None }

    { Throughline = mark "someone wants the harbour dark."
      Ending = mark "will the light burn again?"
      Opening =
        { Place = CastKey "c2"
          Situation = mark "the lamp is out."
          Present = [] }
      Acts = [ act 1 "who took the oil?" (Some page) true; act 2 "where did it go?" None false ]
      Beats =
        [ beat "a1" 1 "the chandler admits the sale." false (Some page) (Some page)
          beat "a2" 1 "the receipt turns up." false (Some page) None
          beat "a3" 1 "the cart tracks lead north." false None None
          beat "a4" 1 "the casks are found in the cave." true None None
          beat "b1" 2 "the buyer shows their hand." true None None ]
      Cast =
        [ entry "c1" CastPerson "Old Keeper" (Some(mark "to be paid and left alone.")) None
          entry "c2" CastPlace "The Lamp Room" None (Some(EntityRef.Location here, page)) ]
      Closed = None
      Truth = None }

/// The story so far follows the canned log page for page (so the canned page's events apply cleanly).
let private followsCanned (canned: Page list) (pages: Page list) =
    pages.Length < canned.Length
    && List.forall2
        (fun (page: Page) (cannedPage: Page) -> (page.Events |> List.filter (_.IsMapDrawn >> not)) = cannedPage.Events)
        pages
        (List.take pages.Length canned)

/// The page the fake engine writes after `pages`. While the story follows the canned log, the next canned page
/// with its events; after that (or for any other story), a canned page's words and dice with no events, so the
/// world stays as it was. Timings carry a "fake" mark so no latency report mistakes it for a real turn.
let nextPage (canned: Page list) (pages: Page list) (input: string) : Page =
    let number = pages.Length

    let page =
        if followsCanned canned pages then
            canned[number]
        else
            let turns = List.tail canned

            { turns[(max 0 (number - 1)) % turns.Length] with
                Requested = []
                Rejected = []
                Repaired = false
                Asides = None
                Counter = None
                ChapterTitle = None
                Chronicle = None
                Plotted = None
                Arced = None
                Interpreted = None
                Cast = None
                Setting = None
                FirstOps = None
                FirstRejected = None
                Events = [] }

    { page with
        Number = number
        Input = input
        Timings = page.Timings.Add("fake", 1.0) }

/// What the words do to the sheets, by Core's own rules (#595): "a hard-won lesson" brings the party a level, "spend all we
/// have" takes their uses, their slots and half of their hit points, and a rest is a real one.
let private sheets (world: World) (input: string) (actions: PlannedAction list) : Event list =
    let says (words: string) = input.Contains(words, StringComparison.OrdinalIgnoreCase)
    let heroes = World.heroes world

    let rest =
        actions
        |> List.tryPick (fun action ->
            match action.Kind with
            | TakeRest kind -> Some kind
            | _ -> None)

    match rest with
    | Some kind -> Rest.rest (Rng.seeded 595UL) world kind
    | None when says "hard-won lesson" ->
        heroes
        |> List.filter (fun hero -> hero.Level < 20)
        |> List.collect (fun hero -> Xp.gained world hero (Srd.xpForLevel[hero.Level] - hero.Xp))
    | None when says "spend all we have" ->
        [ for hero in heroes do
              for name in hero.Resources.Keys do
                  ResourceSet(hero.Id, name, 0)

              yield! Harm.damage hero (hero.Hp.Current / 2) Bludgeoning "a hard day" ]
    | None -> []

/// The words that close the book (#223).
let closes (input: string) = input.Contains("happily ever after", StringComparison.OrdinalIgnoreCase)

/// The words after which the arc makes a place next to the party that no page names (#536).
let sites (input: string) = input.Contains("tar smoke", StringComparison.OrdinalIgnoreCase)

/// That place, as a real arc step makes one.
let private site (world: World) =
    CastMade.made
        1UL
        world
        [ { Key = CastKey "k1"
            Kind = CastPlace
            Name = "The Tar Shed"
            Role = "The fake engine's secret: the lamp oil is hidden here."
            Wants = None
            Bound = None
            Safe = false
            Hub = None
            Pronouns = None } ]

/// A story arc that has run its course, so the fake engine can close a book. Its words are never shown to the reader.
let finishedArc: Arc =
    { Throughline = "The fake engine's throughline: the lamp oil was sold."
      Ending = "The fake engine's ending question: is the lamp lit again?"
      Opening =
        { Place = CastKey "k1"
          Situation = ""
          Present = [] }
      Acts = []
      Beats = []
      Cast = []
      Closed = None
      Truth = None }

/// The canned last page (#223). The book closes in the step after it (`closing`), as in play.
let lastPage (canned: Page list) (number: int) (input: string) : Page =
    { nextPage canned [] input with
        Number = number
        Actions = []
        Rolls = []
        Requested = []
        Rejected = []
        Events = []
        Beat = ""
        Summary = "The party's story came to its end, and the lamp was lit again."
        Narration = "The lamp was lit again, and its light went out over the water. There the story came to its end."
        Shot = None }

/// A sequel's canned opening (#223): the carried world, and the party at the wayside inn.
let sequelOpening (canned: Page list) (sequel: Sequel.Sequel) : Page =
    let sequel = Sequel.startingAt (Sequel.wayside sequel) sequel
    let party = sequel.World.Party |> List.map (fun id -> sequel.World.Characters[id].Name) |> Names.joinAnd

    let place = sequel.World.Locations[sequel.World.PartyLocation].Name

    let picks = Sequel.pick 0UL [] sequel
    let recall = Sequel.recall sequel

    { canned.Head with
        Events =
            sequel.Setup
            @ SequelBegan(picks.Threat, picks.Earlier, recall) :: (sequel.Tale |> List.map LoreAdded)
        Summary = $"The new book began at {place} with {party}."
        Narration = $"{recall}\n\n{party} came rested to {place}, and a new story was about to find them." }

/// The fake engine's suggested moves (#43): the same three every time, so Playwright can find them.
let suggestions: Schema.Suggestions =
    { Bold = "Climb down the cliff face to the ledge"
      Careful = "Search the clifftop for tracks before moving on"
      Strange = "Ask the wind where the compass went" }

/// The fact key the fake engine's tower answer sets (#120).
let towerFact = "tower-distance"

/// A fact key the fake engine tells for "secret": the canned story (silver-compass) already holds it, hidden, so
/// the answer is refused and becomes "you can't tell from here".
let secretFact = "strange-tide-rumors"

/// The fake engine's answers to a question at the table (#120), by the question's words in the asker's prompt (the
/// "THE PLAYER ASKS:" line): "lying" needs an Insight check, "trap" a Perception check, "secret" tells a fact the world
/// already holds under another value (`secretFact`, refused by Ask.settle), anything else the tower's distance, told as a
/// new fact the first time and from what was told after (the prompt's "TOLD AT THE TABLE BEFORE" holds it).
let answer (prompt: string) : Schema.TableAnswer =
    let question =
        prompt.Split('\n')
        |> Array.tryFind _.StartsWith("THE PLAYER ASKS:")
        |> Option.map _.ToLowerInvariant()
        |> Option.defaultValue ""

    if question.Contains "lying" then
        Schema.NeedsCheck
            { Skill = Insight
              Answer = "You can't tell from here; you would have to read them closely." }
    elif question.Contains "trap" then
        Schema.NeedsCheck
            { Skill = Perception
              Answer = "Nothing jumps out at you, but you would have to look carefully to be sure." }
    elif question.Contains "secret" then
        Schema.Told
            { Answer = "The tide brings in nothing but driftwood."
              NewFacts = [ Ask.Fact(secretFact, "nothing but driftwood") ] }
    elif prompt.Contains towerFact then
        Schema.Told
            { Answer = "As you were told, the tower is half a day's walk north, past the old ford."
              NewFacts = [] }
    else
        Schema.Told
            { Answer = "As far as you know, the tower is half a day's walk north, past the old ford."
              NewFacts = [ Ask.Fact(towerFact, "half a day's walk north, past the old ford") ] }

/// The fake engine's rolled world (#42): the same world and party every time, by Core's rules, so Playwright can find
/// it in the wizard's form. The fighter's array is not the class's suggested one (it fills the form as given).
let rolledWorld: Creation.WorldChoice =
    let scores str dex con int wis cha : AbilityScores =
        { Str = str
          Dex = dex
          Con = con
          Int = int
          Wis = wis
          Cha = cha }

    { Title = "The Canal Job"
      Genre = "a heist in a city of canals, lanterns and old money"
      Tone = "quick and sly, with real danger under the jokes"
      Magic = "rare and bought; charms wear off at dawn"
      Limits = "no one flies; the dead stay dead"
      ArtStyle = Illustrate.engraving
      Place = "Gull Steps"
      PlaceDescription = "Worn stone steps down to a black canal, where a hired gondola waits under a broken lamp."
      PlaceLooks = "narrow stone steps to a dark canal, a moored gondola, a broken iron lamp, tall leaning houses"
      Weather = "a warm fog off the lagoon"
      StartHour = 21
      Party =
        [ { Name = "Nell Vane"
            Pronouns = Some Pronouns.She
            Concept = "a cat burglar who never takes the same roof twice"
            Looks = "a wiry young woman, short red hair, a dark green coat, soft boots, a coil of silk rope"
            Class = "rogue"
            Array = scores 12 15 13 14 10 8
            Plus2 = Dexterity
            Plus1 = Intelligence
            Skills = [ Stealth; SleightOfHand; Acrobatics; Perception ]
            Expertise = [ Stealth; SleightOfHand ] }
          { Name = "Aldo"
            Pronouns = Some Pronouns.He
            Concept = "a forger of contracts who swears his ink is honest"
            Looks = "a plump old man, bald, round spectacles, an ink-stained purple robe, a satchel of papers"
            Class = "wizard"
            Array = scores 8 12 13 15 14 10
            Plus2 = Intelligence
            Plus1 = Wisdom
            Skills = [ Arcana; History ]
            Expertise = [] }
          { Name = "Brisa"
            Pronouns = Some Pronouns.She
            Concept = "a gondolier and duellist who owes the house a favour"
            Looks = "a tall woman with a black braid, a striped shirt, a long blue sash, a slim sword at her hip"
            Class = "fighter"
            Array = scores 14 15 13 8 10 12
            Plus2 = Dexterity
            Plus1 = Constitution
            Skills = [ Athletics; Acrobatics ]
            Expertise = [] } ] }

/// The rolled world for a line: a line that mentions twins gets two characters of the same name, who are given two (#582), and the
/// first has no looks, so the wizard's display of Core's reasons can be tested.
let rollWorld (line: string) : Creation.WorldChoice =
    if line.Contains("twins", StringComparison.OrdinalIgnoreCase) then
        { rolledWorld with
            Party =
                rolledWorld.Party
                |> List.mapi (fun index pc ->
                    { pc with
                        Name = "Lio"
                        Looks = if index = 0 then "" else pc.Looks })
                |> List.take 2 }
    else
        rolledWorld

/// The fake chronicler's entry (#29): the same every time, so Playwright can find it in the Journal. A real
/// chronicler's words are never these.
let chronicle: Schema.ChronicleReply =
    { ThesePages =
        "The party kept to the trail of the lost compass, asked along the shore and followed what it learned."
      WholeStory =
        "The party woke at the cliff foot, took up the search for the lost compass and followed its trail along the shore." }

/// The fake storyteller's brief (#222): the same every time.
let brief: Brief.Draft =
    { Premise = "A city of canals whose bells have all fallen silent."
      MainQuest = "Find who is stealing the city's bells."
      People =
        [ { Name = "Oriel Vane"
            Pronouns = Some Pronouns.They
            Nature = "A fence with lovely manners and quick fingers." }
          { Name = "Mother Sabine"
            Pronouns = Some Pronouns.She
            Nature = "A blind abbess who hears every rumour first." } ]
      Places =
        [ { Name = "The Split Oar"
            About = "An inn where nobody asks questions."
            Safe = true }
          { Name = "Tallow Quay"
            About = "A row of foundries that work only at night."
            Safe = false } ] }

/// What the fake storyteller offers in place of a spaceship.
let voidShip = "A ship that sails the dark between the stars, steered by a mage at its helm."

/// The fake quest builder: an answer with a spaceship in it does not fit; any other does.
let builder (pause: CancellationToken -> Task) : BriefStep.Builder =
    { Fits =
        fun question cancel ->
            task {
                do! pause cancel
                let fits = not ((question []).Contains("spaceship", StringComparison.OrdinalIgnoreCase))

                let odds = if fits then Map [ "YES", 0.98; "NO", 0.02 ] else Map [ "YES", 0.03; "NO", 0.97 ]

                return [ Some odds; Some odds ]
            }
      Offer = fun _ _ -> Task.FromResult(Ok { Offer = voidShip })
      Write =
        fun _ cancel ->
            task {
                do! pause cancel
                return Ok brief
            } }

/// A fake backend over canned pages, before chapter titles (see `create`).
let private plain
    (campaigns: CampaignStore.Ready list)
    (known: RegionStore.KnownOpening list)
    (title: string)
    (canned: Page list)
    (pace: float)
    : Backend =
    let pause (milliseconds: int) (cancel: CancellationToken) =
        if pace <= 0.0 then
            Task.CompletedTask
        else
            Task.Delay(TimeSpan.FromMilliseconds(float milliseconds * pace), cancel)

    /// Words that name the milestones give every way a length (#348), so that the map's button is a journey.
    let milestones (world: World) (input: string) =
        if input.Contains("milestones", StringComparison.OrdinalIgnoreCase) then
            [ for from, exit in Road.newWays Evolve.empty world do
                  WayMeasured
                      { One = from
                        Other = exit.To
                        Miles = 6
                        Terrain = Terrain.Open } ]
        else
            []

    let narrate (page: Page) (emit: Emit) (cancel: CancellationToken) =
        task {
            emit (Shared.Stage "narrating")
            let narrating = Telemetry.span "narrate"

            for delta in deltas page.Narration do
                do! pause pauses.Delta cancel
                emit (Shared.NarrationDelta delta)

            (narrating :> IDisposable).Dispose()
            emit (Shared.PageReady page)
            return Ok page
        }

    let party =
        let world = Evolve.ofPages [ canned.Head ]

        world.Party
        |> List.choose (fun id -> World.tryCharacter id world)
        |> List.map (fun hero -> Backend.onCard hero.Name (defaultArg hero.Class "hero"))

    { Tales =
        [ { Key = "canned"
            Title = title
            Genre = "the canned story (fake engine)"
            Party = party
            World = None } ]
        @ List.map campaignTale campaigns
        @ List.map knownTale known
      Lands = Backend.lands @ List.map knownTale known
      // The canned story is the compass's.
      WithHeroes = fun key -> Backend.withHeroes campaigns known (if key = "canned" then "compass" else key)
      Opening =
        fun beginning _ _ emit cancel ->
            task {
                use _opening = Telemetry.span "opening"
                do! pause pauses.Interpret cancel

                // The canned words, over a world and party that are not the canned ones.
                let over spec =
                    { canned.Head with
                        Events = NextLand.begun spec |> Result.defaultValue canned.Head.Events }

                let planned events = { canned.Head with Events = events }

                let page =
                    match beginning with
                    | NextBook(sequel, _) -> sequelOpening canned sequel
                    | Planned events -> planned events
                    | FromTale key ->
                        match campaignOf campaigns key with
                        | Some ready -> planned ready.Events
                        | None when key = "canned" -> canned.Head
                        | None -> Backend.openingOf known key |> Result.map over |> Result.defaultValue canned.Head
                    | Written(spec, _) -> over spec

                return!
                    narrate
                        { page with
                            Timings = page.Timings.Add("fake", 1.0) }
                        emit
                        cancel
            }
      Turn =
        fun header pages sent emit cancel ->
            task {
                let input = sent.Input
                use turn = Telemetry.span "turn"
                turn.Tag("rpggen.input", input)
                let world = Evolve.ofPages pages
                let players = Strangers.known pages world

                // The DM's question, once (#224, #297); words for the sheets get the same reply each time (#525).
                let question =
                    if writesOnSheets input then
                        let able = World.heroes world |> List.filter Sheet.canAct |> List.map _.Name
                        Some(SheetTalk.reply able, None)
                    elif sent.Answering then
                        None
                    else
                        asksInstead world players input
                        |> Option.map (fun question -> question, None)
                        |> Option.orElseWith (fun () ->
                            FakeCompanion.offers players input
                            |> Option.filter (fun _ -> not (Commands.isOrder players input))
                            |> Option.map (fun who -> CompanionPrompts.offer players.Characters[who].Name, Some who))

                let command = Commands.ofInput players input |> Option.map (Result.map (Strangers.named players world))

                // A slash command is parsed as in the real pipeline: refused with its reason (no page), or the
                // canned page carries the command's actions in place of the Interpreter's.
                let put =
                    let here = SheetTalk.namesHere world

                    if sent.Toward.IsSome then
                        None
                    elif SheetTalk.speaksToDm here input && (AlreadyThere.read pages world input).IsSome then
                        Some(SheetTalk.whole input)
                    else
                        putToDm here input

                match Pipeline.journeyOf pages sent, command, question with
                | Error reason, _, _ -> return Error reason
                | Ok None, None, _ when put.IsSome ->
                    emit (Shared.Stage "interpreting")
                    do! pause pauses.Interpret cancel
                    return Ok(Shared.AsksDm put.Value)
                // A journey (#348) is the real one, told in the words that code gives the Narrator.
                | Ok(Some journey), _, _ ->
                    emit (Shared.Stage "rolling")
                    let page, note = JourneyStep.draft header pages input journey
                    do! pause pauses.Roll cancel
                    emit (Shared.Resolved(page.Beat, page.Summary, 0, page.Shot))

                    let! written =
                        narrate
                            { page with
                                Narration = if note.IsSome then JourneyStep.above page + page.Beat else page.Narration }
                            emit
                            cancel

                    return written |> Result.map Shared.Written
                | Ok None, Some(Error reason), _ -> return Error reason
                | Ok None, _, Some question ->
                    emit (Shared.Stage "interpreting")
                    do! pause pauses.Interpret cancel
                    return Ok(Shared.DmAsks question)
                | Ok None, command, _ ->
                    // The canned fight (#102): a turn that mentions wolves starts it, and each turn while it runs plays
                    // the next round, with its own orders; any other turn is the next canned page.
                    match FakeFight.next world pages.Length input with
                    | Some(Error reason) -> return Error reason
                    | fight ->
                        let page =
                            match fight, command with
                            | Some(Ok round), _ -> round
                            | None, None when closes input -> lastPage canned pages.Length input
                            | _, Some(Ok actions) ->
                                { nextPage canned pages input with
                                    Actions = actions }
                            | _ -> nextPage canned pages input

                        // Wren joins or parts when the words say so (#224), after the page's own events; the command asks
                        // anyone here.
                        let page =
                            let confirmed =
                                sent.Invites
                                |> Option.map (fun who ->
                                    { Who = who
                                      By = world.Party.Head
                                      Skill = Persuasion
                                      Food = false }
                                    : Recruit.Ask)

                            match Commands.recruit players input |> Option.orElse confirmed with
                            | Some ask -> FakeCompanion.recruited (Evolve.fold world page.Events) ask page
                            | None -> page

                        let page =
                            { page with
                                Narration = page.Narration + FakeCompanion.words input
                                Events =
                                    let here = Evolve.fold world page.Events

                                    page.Events
                                    @ FakeCompanion.events here input
                                    @ FakeTrader.events here input
                                    @ sheets
                                        here
                                        input
                                        (command |> Option.bind Result.toOption |> Option.defaultValue [])
                                    @ milestones here input }

                        if command.IsNone then
                            emit (Shared.Stage "interpreting")
                            let interpreting = Telemetry.span "interpret"
                            do! pause pauses.Interpret cancel
                            (interpreting :> IDisposable).Dispose()
                            askRuling ()

                        // The fake arc (#225) comes with the page that was asked for it, and its place as safe.
                        let page =
                            if arcStarts input then
                                let drafted =
                                    [ ArcDrafted(arc page.Number world.PartyLocation)
                                      PlaceJudged(world.PartyLocation, true) ]

                                { page with
                                    Events = page.Events @ drafted }
                            else
                                page

                        // The dice lines name the round's wolves, which round 1's own events bring in.
                        let named = if page.Round.IsSome then Evolve.fold world page.Events else world

                        emit (Shared.Interpreted page.Actions)
                        emit (Shared.Stage "rolling")
                        let rolling = Telemetry.span "mechanics"
                        do! pause pauses.Roll cancel
                        (rolling :> IDisposable).Dispose()

                        emit (
                            Shared.Rolled(
                                Slice.rollsShown named (Refusals.told named page.Input page.Actions page.Rolls)
                            )
                        )

                        emit (Shared.Stage "resolving")
                        let resolving = Telemetry.span "resolve"
                        do! pause pauses.Resolve cancel
                        (resolving :> IDisposable).Dispose()
                        emit (Shared.Resolved(page.Beat, page.Summary, page.Rejected.Length, page.Shot))
                        let! written = narrate page emit cancel
                        return written |> Result.map Shared.Written
            }
      Suggest =
        fun _ cancel ->
            task {
                do! pause pauses.Interpret cancel
                return Ok suggestions
            }
      Ask =
        fun _ prompt cancel ->
            task {
                do! pause pauses.Interpret cancel
                return Ok(answer prompt)
            }
      // The prompt carries the reader's line (TablePrompts.rollWorldUser), so the twins mark reaches the fake too.
      RollWorld =
        fun prompt cancel ->
            task {
                do! pause pauses.Resolve cancel
                return Ok(rollWorld prompt)
            }
      Builder = builder (pause pauses.Interpret)
      Chronicle =
        fun _ cancel ->
            task {
                do! pause pauses.Resolve cancel
                return Ok chronicle
            } }

/// The fake chapter titler's titles (#113), taken in order by how many chapters came before: the same every time, so
/// Playwright can find them. A real titler's words are never these.
let chapterTitles =
    [ "The Gathering Dusk"; "A Shadow on the Shore"; "What the Tide Left"; "Embers and Salt" ]

/// The fake chapter titler: the title for the chapter's place in the story (the prompt lists the chapters before it as
/// lines that begin "Chapter").
let chapterTitler: ChapterTitles.Titler =
    fun prompt _ ->
        let before =
            System.Text.RegularExpressions.Regex
                .Matches(prompt, "^Chapter ", System.Text.RegularExpressions.RegexOptions.Multiline)
                .Count

        Task.FromResult(Ok chapterTitles[before % chapterTitles.Length])

/// A fake backend over canned pages (at least the opening and one turn). `pace` scales every pause:
/// 1.0 is realistic, 0.0 is instant (unit tests). Each page that begins a chapter is titled by the fake titler, as
/// the real backend titles it with the model. `campaigns` are begun with their own page 0 under the canned words.
let createWith
    (campaigns: CampaignStore.Ready list)
    (known: RegionStore.KnownOpening list)
    (title: string)
    (canned: Page list)
    (pace: float)
    : Backend =
    let backend = plain campaigns known title canned pace

    { backend with
        Opening = ChapterTitles.opening chapterTitler backend.Opening
        // A command to go is the map's button here too.
        Turn =
            ChapterTitles.turn chapterTitler (fun header pages sent emit cancel ->
                Pipeline.withGo pages sent emit (fun sent emit -> backend.Turn header pages sent emit cancel)) }

/// `createWith` no campaigns and no known lands.
let create = createWith [] []

/// The canned story in `folder` (story.json + pages.jsonl), checked to hold an opening and at least one turn.
let load (folder: string) : Result<Store.Story, string> =
    let full = Path.GetFullPath folder

    match Path.GetDirectoryName full |> Option.ofObj with
    | None -> Error $"no parent folder for {full}"
    | Some parent ->
        Store.load (Store.StoriesRoot parent) (Path.GetFileName full)
        |> Result.bind (fun story ->
            if story.Pages.Length < 2 then
                Error $"{full}: a canned story needs an opening and at least one turn"
            else
                Ok story)

/// The words that end the act in play. As in a real story, the page's last steps then write the next act for a time.
let endsAct (input: string) = input.Contains("the curtain falls", StringComparison.OrdinalIgnoreCase)

/// `plotter`'s step after each page, but after the last page (`closes`) the step that closes the book (#223), after
/// `sites` the step that makes a place of the arc's, and after `endsAct` the step that ends an act: recorded where the plot
/// step records it. `planning`: tells that an act is being written, and takes the time.
let closing
    (root: Store.StoriesRoot)
    (planning: unit -> Task)
    (step: StoryHeader -> Page list -> Task<unit>)
    (header: StoryHeader)
    (pages: Page list)
    =
    task {
        let world = Evolve.ofPages pages

        let record (last: Page) events =
            match Store.appendPlot root header.Id last.Number world.Notebook events with
            | Ok() -> ()
            | Error error -> Log.write "Fake engine" (Log.because "the plot step was not kept" error)

        match List.tryLast pages with
        | Some last when closes last.Input -> record last [ ArcDrafted finishedArc; BookClosed last.Number ]
        | Some last when sites last.Input -> record last (site world)
        | Some last when endsAct last.Input ->
            do! planning ()
            let arc = arc last.Number world.PartyLocation
            record last (ArcDrafted arc :: StoryArc.ended arc last.Number 1)
        | _ -> do! step header pages
    }

/// The fake plotter's plan (#30): the same every time. A real plotter's words are never these, and none of them is
/// ever shown to the reader.
let plan: Plot.Plan =
    { Secrets =
        [ { Truth = "The fake engine's secret: the lighthouse keeper sold the lamp oil."
            Clues =
              [ { Clue = "The lamp room smells of fish oil, not whale oil."
                  Where = Anywhere "anyone who climbs to the lamp notices it" }
                { Clue = "A chandler's receipt for forty casks, signed by the keeper."
                  Where = Anywhere "it turns up among any papers the party searches" } ] } ]
      Aims =
        [ { Name = "The fake engine's aim: the light fails"
            Owner = OwnerId Notebook.nobody
            Wants = "" } ]
      Scene =
        { Question = "The fake engine's scene: will the party reach the cave before dark?"
          Endings = [ "they reach it"; "night catches them on the cliff" ] } }

/// The fake plot step's calls (#30, `--fake`): no side question but what a person sells is ever answered (so nothing is
/// found or closed), and the plotter always writes `plan`.
let plotter: PlotStep.Plotter =
    { Odds = fun _ _ _ _ -> Task.FromResult [ None; None ]
      Plan = fun _ _ _ -> Task.FromResult(Ok plan)
      Scene = fun _ _ -> Task.FromResult(Ok({ Scene = plan.Scene }: Plot.NextScene))
      // No arc in the fake engine's stories (#211): its pages are canned.
      Arc = None
      Looks = None
      Shops = Some FakeTrader.sells
      Ways = None
      Beside = None }
