/// The next book after a closed one (#223, docs/design/sequel-books.md): what its page 0 makes is exactly the carried
/// world, what carries over and what does not, and nothing the players never met is shown.
module RPGGen.Core.Tests.SequelTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let blank: Page =
    { Number = 0
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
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
      Events = []
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private arc: Arc =
    { Throughline = "the ferryman's lie"
      Ending = "who sank the ferry?"
      Opening =
        { Place = CastKey "k1"
          Situation = ""
          Present = [] }
      Acts = []
      Beats = []
      Cast = []
      Closed = None
      Truth = None }

/// A closed book whose one turn page's events are `events`, its words `narration`; `made`: what its arc made after it.
let closedBook (events: Event list) (narration: string) (made: Event list) =
    [ { blank with
          Events = setupEvents
          Summary = "They came to the cliff." }
      { blank with
          Number = 1
          Events = events
          Narration = narration
          Summary = "They found the ferry."
          Arced = Some(made @ [ ArcDrafted arc; BookClosed 1 ]) } ]

let private tam = CharacterId "old-tam"

let private sequelOf pages = Expect.wantOk (Sequel.ofBook "Mill Ford" pages) "a sequel"

/// The book after `sequel`, closed on the page after its first: that page's events, its words and what its arc made.
let private nextBook (sequel: Sequel.Sequel) (events: Event list) (narration: string) (made: Event list) =
    let started = Sequel.startingAt (Sequel.wayside sequel) sequel
    let recall = Sequel.recall started

    match closedBook events narration made with
    | first :: rest ->
        { first with
            Events = started.Setup @ Sequel.began (Sequel.pick 1UL [] started) recall started
            Narration = recall + "\n\nRain fell on the inn." }
        :: rest
    | [] -> failtest "no pages"

let private thirdOf pages = Expect.wantOk (Sequel.ofBook "Mill Ford, book 2" pages) "a third book"

let private played ops =
    let _, events = apply world ops
    events

let private person name place : Character =
    { world.Characters[CharacterId "old-tam"] with
        Id = CharacterId(Slug.ofName name)
        Name = name
        Concept = "the secret murderer"
        Location = place
        Equipped = Set.empty }

[<Tests>]
let tests =
    testList
        "sequel"
        [ testPropertyWithConfig
              PropertyTests.config
              "page 0's events make exactly the carried world, and it keeps the invariants"
              (fun (ops: Op list, seed: int) ->
                  let _, events, _ = PropertyTests.run (ops, seed)
                  let pages = closedBook events "" []

                  match Sequel.ofBook "Mill Ford" pages with
                  | Error _ -> Expect.isFalse (Sequel.mayFollow (Evolve.ofPages pages)) "only when none may follow"
                  | Ok sequel ->
                      Expect.equal (Evolve.fold Evolve.empty sequel.Setup) sequel.World "fold is state"
                      Expect.isEmpty (Invariants.check Evolve.empty sequel.World) "invariants")

          testPropertyWithConfig
              PropertyTests.config
              "with all of it made by the arc and some of it named: exact, whole, and the unnamed still unknown"
              (fun (ops: Op list, seed: int) ->
                  let _, events, _ = PropertyTests.run (ops, seed)

                  let made =
                      events
                      |> List.choose (fun event ->
                          match event with
                          | CharacterCreated character -> Some(Character character.Id, character.Name)
                          | ItemCreated item -> Some(Item item.Id, item.Name)
                          | LocationCreated place -> Some(Location place.Id, place.Name)
                          | _ -> None)

                  let told =
                      made
                      |> List.indexed
                      |> List.filter (fun (index, _) -> (index + seed) % 2 = 0)
                      |> List.map (snd >> snd)

                  let pages = closedBook [] (String.concat ", " told) events
                  let finished = Evolve.ofPages pages

                  match Sequel.ofBook "Mill Ford" pages with
                  | Error _ -> Expect.isFalse (Sequel.mayFollow finished) "only when none may follow"
                  | Ok sequel ->
                      let next = sequel.World
                      Expect.equal (Evolve.fold Evolve.empty sequel.Setup) next "fold is state"
                      Expect.isEmpty (Invariants.check Evolve.empty next) "invariants"

                      let kept entity =
                          match entity with
                          | Character id -> next.Characters.ContainsKey id
                          | Item id -> next.Items.ContainsKey id
                          | Location id -> next.Locations.ContainsKey id
                          | Quest _ -> true

                      let unmet = PlayersView.unrevealed pages "" finished
                      let known = made |> List.map fst |> List.filter (unmet.Contains >> not)
                      Expect.isEmpty (known |> List.filter (kept >> not)) "nothing the players know is left out"

                      let secret = PlayersView.unrevealed [ { blank with Events = sequel.Setup } ] "" next

                      // What the known wear is known with them.
                      let worn =
                          next.Characters.Values
                          |> Seq.filter (fun person -> not (secret.Contains(Character person.Id)))
                          |> Seq.collect _.Equipped
                          |> Seq.map Item
                          |> Set.ofSeq

                      // Nor is where the party stands: here its moves are among the arc's events, in play the page's own.
                      let lost = Set.filter kept unmet - secret - worn - Set.singleton (Location next.PartyLocation)
                      Expect.isEmpty lost "a kept secret is still one")

          test "the length asked for goes on from book to book, and nothing else of the brief (#222)" {
              let brief: QuestBrief =
                  { Premise = "A cold coast."
                    MainQuest = "Find the lost bell."
                    People = []
                    Places = []
                    Scale = StoryScale.Campaign }

              let next = sequelOf (closedBook [ BriefGiven brief ] "" [])

              let after =
                  match closedBook [] "" [] with
                  | first :: rest -> sequelOf ({ first with Events = next.Setup } :: rest)
                  | [] -> failtest "no pages"

              for scale in [ StoryScale.Short; StoryScale.Full; StoryScale.Campaign ] do
                  let asked = BriefGiven { brief with Scale = scale }
                  let opened = Evolve.fold Evolve.empty (sequelOf (closedBook [ asked ] "" [])).Setup
                  Expect.equal opened.Scale (Some scale) "the length asked for"

              for sequel in [ next; after ] do
                  let opened = Evolve.fold Evolve.empty sequel.Setup
                  Expect.equal opened sequel.World "through the log"
                  Expect.equal (StoryArc.nodesOf opened) 5 "as long"
                  Expect.isNone opened.Brief "not what was asked for"

              Expect.isFalse
                  ((sequelOf (closedBook [] "" [])).Setup |> List.exists _.IsScaleKept)
                  "no length asked for: the events are as before"
          }

          test "no book follows an open one, nor one whose party is dead" {
              let opened = [ { blank with Events = setupEvents } ]
              Expect.isError (Sequel.ofBook "Mill Ford" opened) "open"

              let dead = world.Party |> List.map (fun id -> LifeChanged(id, Dead))

              Expect.isError (Sequel.ofBook "Mill Ford" (closedBook dead "" [])) "all dead"
          }

          test "the party keeps its gear, gold and level, is rested, and wakes a week later where the book ended" {
              let events =
                  played
                      [ Damage(CharacterId "mira", "rocks", Nuisance, Cold)
                        AddCondition(CharacterId "bram", Poisoned, None)
                        ChangeGold(CharacterId "mira", 5)
                        AwardXp("deeds", High) ]

              let before = Evolve.fold world events
              let sequel = sequelOf (closedBook events "" [])
              let next = sequel.World
              Expect.equal next.Party world.Party "the same party, in order"

              for id in world.Party do
                  let was, now = before.Characters[id], next.Characters[id]
                  Expect.equal now.Purse was.Purse "gold"
                  Expect.equal (now.Xp, now.Level) (was.Xp, was.Level) "xp and level"
                  Expect.equal now.Hp.Current now.Hp.Max "whole"
                  Expect.isEmpty now.Conditions "nothing in effect"

              Expect.equal next.Items before.Items "every thing where it was"
              Expect.equal next.PartyLocation before.PartyLocation "the same place"
              let days clock = World.minutes clock / 1440
              Expect.equal (days next.Clock - days before.Clock) 7 "a week"
              Expect.equal (World.minutes next.Clock % 1440) (8 * 60) "in the morning"
              let evening = Evolve.fold next [ TimeAdvanced(12 * 60) ]
              Expect.isNone (Rest.restRefusal evening LongRest) "and may go to bed at eight in the evening"
              Expect.isSome (Rest.restRefusal next LongRest) "but not again at once"
          }

          test "a sequel to a book older than #311 opens, and still nobody's pronouns are guessed" {
              let older =
                  closedBook [] "" []
                  |> List.map (fun page ->
                      { page with
                          Events =
                              page.Events
                              |> List.map (function
                                  | CharacterCreated who -> CharacterCreated { who with Pronouns = None }
                                  | other -> other) })

              let next = (sequelOf older).World
              Expect.equal next.Party world.Party "the same party"
              Expect.all next.Characters.Values _.Pronouns.IsNone "none, as before"
              let kept = (sequelOf (closedBook [] "" [])).World
              Expect.equal (mira' kept).Pronouns (Some Pronouns.She) "a hero who has them keeps them"
          }

          test "the finished book's arc stays behind, and its story is a tale apart from the world" {
              let sequel = sequelOf (closedBook [] "" [])
              Expect.isNone sequel.World.Arc "no arc"
              Expect.equal sequel.World.Lore world.Lore "only what the world was written with"

              Expect.equal
                  sequel.Tale
                  [ "In the earlier book \"Mill Ford\": They came to the cliff."
                    "In the earlier book \"Mill Ford\": They found the ferry." ]
                  "told, a line for each page"

              Expect.isFalse (sequel.Tale |> List.exists _.Contains(arc.Throughline)) "the settled secret is not told"

              // The next book but one: page 0 holds the first book's tale as lore, and it is still a tale.
              let second =
                  match closedBook [] "" [] with
                  | first :: rest ->
                      { first with
                          Events = sequel.Setup @ List.map LoreAdded sequel.Tale }
                      :: rest
                  | [] -> []

              let third = Expect.wantOk (Sequel.ofBook "Mill Ford, book 2" second) "a third book"
              Expect.equal third.World.Lore world.Lore "still no tale in the world"
              Expect.equal (List.take 2 third.Tale) sequel.Tale "the first book's, first"
              Expect.equal third.Tale.Length 4 "then the second's"
          }

          test
              "what pages wrote of facts, lore and a place's state stays behind; what the world was written with goes on" {
              let here = Location world.PartyLocation

              let written =
                  [ FactSet("ferry", "it runs at dawn")
                    FactSet("miller", "he is honest")
                    LoreAdded "The river has a name." ]

              let turned =
                  [ FactSet("miller", "he is a thief")
                    FactSet("noise", "something thuds below")
                    LoreAdded "The bell is a vessel."
                    TagSet(here, "the-humming-is-deafening") ]

              let pages =
                  match closedBook turned "" [] with
                  | first :: rest ->
                      { first with
                          Events = first.Events @ written }
                      :: rest
                  | [] -> []

              let next = (sequelOf pages).World
              Expect.equal (next.Facts.TryFind "ferry") (Some "it runs at dawn") "a written fact"
              Expect.isFalse (next.Facts.ContainsKey "miller") "one a page changed"
              Expect.isFalse (next.Facts.ContainsKey "noise") "a page's own"
              Expect.equal next.Lore (world.Lore @ [ "The river has a name." ]) "the written lore"

              Expect.isFalse
                  (next.Locations[world.PartyLocation].Tags.Contains "the-humming-is-deafening")
                  "the place is itself again"
          }

          test "the player sets a hero's line and pronouns; a blank one, or one for somebody else, changes nothing" {
              let sequel = sequelOf (closedBook [] "" [])
              let mira, bram = CharacterId "mira", CharacterId "bram"

              // A book from before #311: nobody in it has pronouns.
              let older =
                  { sequel with
                      World =
                          { sequel.World with
                              Characters =
                                  sequel.World.Characters |> Map.map (fun _ who -> { who with Pronouns = None }) } }

              let line id concept pronouns : Sequel.HeroLine =
                  { Id = id
                    Concept = concept
                    Pronouns = pronouns }

              let next =
                  older
                  |> Sequel.withLines
                      [ line mira (Some " keeper of the ford ") (Some Pronouns.They)
                        line bram (Some "  ") None
                        line tam (Some "a king") (Some Pronouns.He) ]

              let line id = next.World.Characters[id].Concept
              let pronouns id = next.World.Characters[id].Pronouns
              Expect.equal (line mira) "keeper of the ford" "reworded"
              Expect.equal (line bram) world.Characters[bram].Concept "as it was"
              Expect.equal (line tam) sequel.World.Characters[tam].Concept "not the party's"
              Expect.equal (pronouns mira) (Some Pronouns.They) "chosen"
              Expect.isNone (pronouns bram) "not chosen"
              Expect.isNone (pronouns tam) "nor for somebody else"
              Expect.equal (Evolve.fold Evolve.empty next.Setup) next.World "fold is state"
          }

          test "the picks never repeat the finished book's kinds, and every other kind comes up" {
              let sequel = sequelOf (closedBook [] "" [])
              let old = [ Sequel.threats[2]; Sequel.threats[3] ]
              let picked = [ for seed in 0UL .. 59UL -> Sequel.pick seed old sequel ]

              Expect.equal
                  (picked |> List.map _.Threat |> Set.ofList)
                  (Set.ofList (List.except old Sequel.threats))
                  "all but the old"

              Expect.equal (picked |> List.map _.Stake |> Set.ofList) (Set.ofList Sequel.stakes) "every stake"
              Expect.contains Sequel.threats (Sequel.pick 5UL Sequel.threats sequel).Threat "all of them old: any"
          }

          test "after a curse the next book has no rite, and after a rite no curse" {
              let sequel = sequelOf (closedBook [] "" [])
              let curse, rite = Sequel.threats[2], Sequel.threats[3]

              for old in [ curse; rite ] do
                  let picked = [ for seed in 0UL .. 29UL -> (Sequel.pick seed [ old ] sequel).Threat ] |> Set.ofList

                  Expect.equal picked (Set.ofList (List.except [ curse; rite ] Sequel.threats)) old
          }

          test
              "another book after the same one has none of the others' threats while any is left, and no place like theirs" {
              let sequel = sequelOf (closedBook [] "" [])
              let old = [ Sequel.threats[0] ]

              let opening (place: string) (threat: string) =
                  let start: ArcDraft.NewPlace =
                      { Name = place
                        Description = "a town"
                        Visual = "a town" }

                  { blank with
                      Events = (Sequel.startingAt start sequel).Setup @ [ SequelBegan(threat, [], "") ] }

              // One more each time, as a player who is never content would begin them.
              let picked =
                  ([], [ 1..11 ])
                  ||> List.fold (fun begun _ ->
                      let next = Sequel.pick 7UL old (Sequel.besides begun sequel)
                      begun @ [ opening "Glasswater" next.Threat ])
                  |> fun begun -> (Sequel.besides begun sequel).Others |> List.choose _.Threat

              Expect.equal (Set.ofList picked) (Set.ofList (List.except old Sequel.threats)) "every kind once"

              let others = Sequel.besides [ opening "Glasswater" Sequel.threats[5] ] sequel

              let offer: ArcDraft.NewPlace =
                  { Name = "Glasswater"
                    Description = "a town"
                    Visual = "a town" }

              Expect.isOk (Sequel.choosePlace 0UL sequel [ offer ]) "free"
              Expect.isError (Sequel.choosePlace 0UL others [ offer ]) "taken"
          }

          test "what code wrote about the last book names nothing of this one" {
              let bell =
                  { (Seq.head world.Items.Values) with
                      Id = ItemId "drowned-bell"
                      Name = "The Drowned Bell"
                      Holder = InLocation(LocationId "bell-cellar") }

              let cellar =
                  { world.Locations[world.PartyLocation] with
                      Id = LocationId "bell-cellar"
                      Name = "Bell Cellar"
                      Exits = [] }

              let recall = "A week had gone by since the events of \"The Drowned Bell\"."

              let pages kept rest =
                  [ { blank with
                        Events = setupEvents @ kept
                        Narration = $"{recall}\n\n{rest}" }
                    { blank with
                        Number = 1
                        Arced = Some [ ItemCreated bell; LocationCreated cellar ] } ]

              let unknown pages = PlayersView.unrevealed pages "" (Evolve.ofPages pages)
              let began = [ SequelBegan("a sickness", [], recall) ]
              let made = set [ Item bell.Id; Location cellar.Id ]
              Expect.equal (unknown (pages began "They came to an inn.")) made "both unmet"

              Expect.equal
                  (unknown (pages began "They came to an inn, and a cellar under it, the Bell Cellar."))
                  (set [ Item bell.Id ])
                  "the storyteller's own words do name it"

              Expect.equal
                  (unknown (pages [] "They came to an inn."))
                  (set [ Location cellar.Id ])
                  "without the event, as any page's words"
          }

          test "the kinds of threat of every earlier book are ruled out, while a kind is left" {
              let threats = Sequel.threats

              let after threat earlier =
                  match closedBook [] "" [] with
                  | first :: rest ->
                      sequelOf (
                          { first with
                              Events = first.Events @ [ SequelBegan(threat, earlier, "") ] }
                          :: rest
                      )
                  | [] -> failtest "no pages"

              let picked old sequel = [ for seed in 0UL .. 59UL -> (Sequel.pick seed old sequel).Threat ] |> Set.ofList

              let third = after threats[5] [ threats[0]; threats[1] ]

              Expect.equal
                  (picked [ threats[6] ] third)
                  (Set.ofList (List.except [ threats[0]; threats[1]; threats[5]; threats[6] ] threats))
                  "the finished book's, picked and found, and those before it"

              Expect.equal
                  (Sequel.pick 1UL [ threats[6] ] third).Earlier
                  [ threats[5]; threats[6]; threats[0]; threats[1] ]
                  "all kept for the next, newest first"

              Expect.equal
                  (picked [] (after threats[5] (List.except [ threats[5] ] threats)))
                  (Set.ofList (List.except [ threats[5] ] threats))
                  "none left: only the finished book's own"
          }

          test "an inn of code's own is never one a book has had" {
              let first = sequelOf (closedBook [] "" [])
              let inn = Sequel.wayside first
              let begun = Sequel.startingAt inn first
              Expect.notEqual (Sequel.wayside begun).Name inn.Name "the book after it"

              let beside = Sequel.besides [ { blank with Events = begun.Setup } ] first
              Expect.notEqual (Sequel.wayside beside).Name inn.Name "another after the same book"
          }

          test "what has come back does so again only when nothing else can, and then the one longest ago" {
              let promise =
                  PromiseMade
                      { Id = PromiseId "old-tam-1"
                        From = tam
                        Amount = 20
                        Item = None
                        For = "the boat"
                        Made = world.Clock
                        Open = true }

              // Nobody else is known: everybody but Tam is a foe.
              let foes =
                  world.Characters.Values
                  |> Seq.filter (fun who -> who.Kind = NonPlayer && who.Id <> tam)
                  |> Seq.map (fun who -> AttitudeChanged(who.Id, Hostile))
                  |> Seq.toList

              let first =
                  sequelOf (closedBook (foes @ [ promise ] @ played [ StartQuest("The Ferry", "raise it") ]) "" [])

              let back sequel =
                  match (Sequel.pick 1UL [] sequel).Thread with
                  | Some(Sequel.Person(id, _)) -> Id.character id
                  | Some(Sequel.Errand quest) -> quest.Title
                  | None -> "nobody"

              let second = thirdOf (nextBook first [] "" [])
              let third = thirdOf (nextBook second [] "" [])
              let fourth = thirdOf (nextBook third [] "" [])

              Expect.equal
                  (List.map back [ first; second; third; fourth ])
                  [ "old-tam"; "The Ferry"; "old-tam"; "The Ferry" ]
                  "in turn"

              // A book begun before this was kept knows of none.
              let older =
                  match nextBook first [] "" [] with
                  | opening :: rest ->
                      { opening with
                          Events = opening.Events |> List.filter (_.IsCameBack >> not) }
                      :: rest
                  | [] -> []

              Expect.equal (back (thirdOf older)) "old-tam" "an older story"
          }

          test "one thing comes back: an owed promise first, else a quest, else someone known, never a secret or a foe" {
              let thread events made = (Sequel.pick 1UL [] (sequelOf (closedBook events "" made))).Thread

              let promise =
                  PromiseMade
                      { Id = PromiseId "old-tam-1"
                        From = tam
                        Amount = 20
                        Item = None
                        For = "the boat"
                        Made = world.Clock
                        Open = true }

              let quest = played [ StartQuest("The Ferry", "raise it") ]

              let comesBack events made =
                  match thread events made with
                  | Some(Sequel.Person(id, _)) -> Some id
                  | _ -> None

              Expect.equal (comesBack (quest @ [ promise ]) []) (Some tam) "the promise"

              // A companion who owes is no one from the past: they stand in the party (#324).
              Expect.isTrue
                  (thread (quest @ [ promise ] @ played [ JoinParty(tam, "fighter") ]) []).Value.IsErrand
                  "a companion's promise"

              Expect.isTrue (thread quest []).Value.IsErrand "the quest"

              let foes =
                  world.Characters.Values
                  |> Seq.filter (fun who -> who.Kind = NonPlayer)
                  |> Seq.map (fun who -> AttitudeChanged(who.Id, Hostile))
                  |> Seq.toList

              Expect.isNone (thread foes [ CharacterCreated(person "Oriel Vane" world.PartyLocation) ]) "nobody"
              let friend = foes @ [ AttitudeChanged(tam, Friendly) ]
              Expect.equal (comesBack friend []) (Some tam) "a friend"
          }

          test "the new book starts at an offered place with a name unlike the world's, and never a stock one" {
              let sequel = sequelOf (closedBook [] "" [])

              let offer name : ArcDraft.NewPlace =
                  { Name = name
                    Description = "a town of glassblowers"
                    Visual = "chimneys" }

              let known = world.Locations[world.PartyLocation].Name

              let offered =
                  [ offer known; offer "Oakhaven Wharf"; { offer "Bare" with Description = " " }; offer "Glasswater" ]

              for seed in 0UL .. 5UL do
                  let place = Expect.wantOk (Sequel.choosePlace seed sequel offered) "a place"
                  Expect.equal place.Name "Glasswater" "the only one that fits"

              Expect.isError (Sequel.choosePlace 1UL sequel (List.take 3 offered)) "none fits"

              let begun = Sequel.startingAt (offer "Glasswater") sequel
              let next = begun.World
              Expect.equal next.Locations[next.PartyLocation].Name "Glasswater" "there"

              for id in next.Party do
                  Expect.equal next.Characters[id].Location next.PartyLocation "all of them"

              let leads from toward = next.Locations[from].Exits |> List.exists (fun way -> way.To = toward)
              Expect.isTrue (leads next.PartyLocation world.PartyLocation) "the road back"
              Expect.isTrue (leads world.PartyLocation next.PartyLocation) "and there"
              Expect.equal (Evolve.fold Evolve.empty begun.Setup) next "fold is state"
              Expect.isEmpty (Invariants.check Evolve.empty next) "invariants"
          }

          test "the drafts are held to the picks: one comes back, once and by name; nobody else of the first book does" {
              let sequel =
                  sequelOf (
                      closedBook
                          []
                          "Gondolier Rocco waves."
                          [ CharacterCreated(person "Gondolier Rocco" world.PartyLocation) ]
                  )

              let rocco = CharacterId "gondolier-rocco"

              let picks: Sequel.Picks =
                  { Threat = "a sickness"
                    Earlier = []
                    Stake = "one person's life"
                    Thread = Some(Sequel.Person(rocco, "whom the party has met")) }

              let entry name kind : ArcDraft.Cast =
                  { Name = name
                    Pronouns = None
                    Kind = kind
                    Role = "somebody"
                    Wants = ""
                    Safety = ArcDraft.Dangerous
                    Hub = ArcDraft.NotHub }

              let act owner needs : ArcDraft.Act =
                  { Question = "Will it hold?"
                    Front =
                      { Name = "The fever"
                        Owner = owner
                        Wants = ""
                        Steps = [ "one"; "two"; "three" ]
                        Pace = ClockPace.Steady }
                    TurningPoint =
                      { What = "The well runs black."
                        Lead = "a smell"
                        Needs = needs } }

              let spine cast present : ArcDraft.Spine =
                  { Throughline = "a fever"
                    Ending = "Does the child live?"
                    Cast = cast
                    Opening =
                      { Situation = "A child falls."
                        Present = present }
                    Acts = [ act "Rocco" [ "The Gondolier Rocco"; "Sister Ash" ]; act "Rocco" []; act "nobody" [] ] }

              let world = (Sequel.startingAt (Sequel.wayside sequel) sequel).World
              let oldTam = world.Characters[tam].Name

              let drafted =
                  spine
                      [ entry "Rocco" ArcDraft.Person
                        entry oldTam ArcDraft.Person
                        entry "Sister Ash" ArcDraft.Person ]
                      [ "Sister Ash"; "Rocco" ]

              let held = Sequel.heldSpine picks sequel drafted
              Expect.equal (held.Cast |> List.map _.Name) [ "Gondolier Rocco"; "Sister Ash" ] "cast"
              Expect.equal held.Opening.Present [ "Gondolier Rocco"; "Sister Ash" ] "there, once"
              Expect.equal held.Acts[0].Front.Owner StoryArc.nobody "act 1's front is not his"
              Expect.equal held.Acts[1].Front.Owner "Gondolier Rocco" "a later one may be"
              Expect.equal held.Acts[0].TurningPoint.Needs [ "Gondolier Rocco"; "Sister Ash" ] "by name"

              let left = Sequel.heldSpine picks sequel (spine [ entry "Sister Ash" ArcDraft.Person ] [])
              Expect.equal left.Cast.Head.Name "Gondolier Rocco" "cast by code when the writer forgot him"

              let arc = Expect.wantOk (StoryArc.ofSpine world world.PartyLocation 0 held) "an arc"

              Expect.equal
                  (arc.Cast |> List.choose StoryArc.entityOf)
                  [ Location world.PartyLocation; Character rocco ]
                  "he is the one the party knows"

              let detail: ArcDraft.Detail =
                  { Cast = [ entry "Rocco" ArcDraft.Person; entry oldTam ArcDraft.Person ]
                    Beats =
                      [ { What = "He coughs."
                          Lead = "a cough"
                          Needs = [ "Rocco" ] } ] }

              let held = Sequel.heldDetail picks sequel detail
              Expect.equal (held.Cast |> List.map _.Name) [ "Gondolier Rocco" ] "the detail's cast"
              Expect.equal held.Beats.Head.Needs [ "Gondolier Rocco" ] "and needs"
          }

          test
              "whoever's danger the heroes ended stays in the tale of that book; one they hold comes along (docs/design/deed-turns.md)" {
              let front: Front =
                  { Name = "The Pale Mist"
                    Owner = Some(CastKey "k2")
                    Wants = "silence"
                    Steps = [] }

              let owned =
                  { arc with
                      Acts =
                          [ { Number = 1
                              Question = "who?"
                              Front = front
                              Began = Some 0
                              Ended = Some 1
                              Detailed = true
                              Before = None
                              Land = None } ]
                      Cast =
                          [ { Key = CastKey "k2"
                              Kind = CastPerson
                              Name = "Old Tam"
                              Role = "the ferryman"
                              Wants = None
                              Bound = Some(Character tam, 0)
                              Safe = false
                              Hub = None
                              Pronouns = None } ] }

              let book (how: Faced) events =
                  [ { blank with Events = setupEvents }
                    { blank with
                        Number = 1
                        Events = events
                        Narration = "Old Tam gave way."
                        Summary = "Old Tam gave way."
                        Arced = Some [ ArcDrafted owned; MomentFaced(1, 1, how); BookClosed 1 ] } ]

              let deed cameOff = Faced.Deed(CharacterId "mira", "Mira stops him", None, cameOff)
              let isThere pages = (sequelOf pages).World.Characters.ContainsKey tam
              let beaten = sequelOf (book (deed true) [])
              Expect.isFalse (beaten.World.Characters.ContainsKey tam) "beaten: not in the next book"
              Expect.isTrue (beaten.Tale |> List.exists _.Contains("Old Tam")) "but in the tale"

              Expect.isFalse
                  (beaten.World.Items.Values |> Seq.exists (fun item -> item.Holder = HeldBy tam))
                  "nor what he had on him"

              Expect.isTrue (isThere (book (deed false) [])) "he won"
              Expect.isTrue (isThere (book Faced.NothingLeft [])) "nobody did anything"
              Expect.isTrue (isThere (book (deed true) [ BoundSet(tam, true) ])) "a prisoner"

              // The names of the new plan's dangers.
              let picks = Sequel.pick 1UL [] beaten

              let act name owner : ArcDraft.Act =
                  { Question = "?"
                    Front =
                      { Name = name
                        Owner = owner
                        Wants = ""
                        Steps = []
                        Pace = ClockPace.Steady }
                    TurningPoint = { What = ""; Lead = ""; Needs = [] } }

              let spine acts : ArcDraft.Spine =
                  { Throughline = ""
                    Ending = ""
                    Cast = []
                    Opening = { Situation = ""; Present = [] }
                    Acts = acts }

              let old: ArcDraft.Cast =
                  { Name = "Old Tam"
                    Kind = ArcDraft.Person
                    Role = ""
                    Wants = ""
                    Safety = ArcDraft.Dangerous
                    Hub = ArcDraft.NotHub
                    Pronouns = None }

              let held =
                  Sequel.heldSpine
                      picks
                      beaten
                      { spine [ act "The Toll" StoryArc.nobody ] with
                          Cast = [ old ] }

              Expect.isFalse
                  (held.Cast |> List.exists (fun entry -> entry.Name = "Old Tam"))
                  "nor comes back by his own name"

              Expect.equal
                  (Sequel.echoes
                      picks
                      beaten
                      (spine [ act "The Iron Mist" StoryArc.nobody; act "The Toll" "Captain Reed" ]))
                  [ "The Iron Mist", "The Pale Mist" ]
                  "it sounds like the old one"
          }

          test "a dead member stays behind as a body, and a finished quest is not taken on again" {
              let events =
                  played [ StartQuest("The Compass", "find it"); StartQuest("The Ferry", "raise it") ]
                  @ [ LifeChanged(CharacterId "bram", Dead); QuestEnded(QuestId "the-compass", Completed "found") ]

              let next = (sequelOf (closedBook events "" [])).World
              Expect.equal next.Party [ CharacterId "mira" ] "Mira goes on"
              let bram = next.Characters[CharacterId "bram"]
              Expect.equal (bram.Kind, bram.Life) (NonPlayer, Dead) "a body"
              Expect.equal (next.Quests.Keys |> Seq.toList) [ QuestId "the-ferry" ] "only the open quest"
          }

          test "a trader keeps the shop in the next book, without the things that stay behind (#582)" {
              let shop: Shop =
                  { Stock = Map [ "rope", 2 ]
                    Goods = [ ItemId "gone-with-the-book" ]
                    Till = 40
                    Mood = Warm
                    Haggled = None }

              let next = sequelOf (closedBook [ ShopSet(tam, shop) ] "" [])

              Expect.equal
                  next.World.Shops
                  (Map [ tam, { shop with Goods = []; Till = 50 } ])
                  "a week's trade in the till"

              let rich = sequelOf (closedBook [ ShopSet(tam, { shop with Till = 90 }) ] "" [])
              Expect.equal rich.World.Shops[tam].Till 90 "never less than it was"
              Expect.equal (Evolve.fold Evolve.empty next.Setup) next.World "fold is state"
          }

          test "what a page tagged somebody with is over in the next book, but for who hides and for a foe (#582)" {
              let mira = CharacterId "mira"
              let netta = person "Netta Crane" world.PartyLocation

              let foe =
                  { person "Oriel Vane" world.PartyLocation with
                      Attitude = Hostile }

              let events =
                  [ CharacterCreated netta
                    CharacterCreated foe
                    TagSet(Character netta.Id, "fled")
                    TagSet(Character foe.Id, "captive")
                    TagSet(Character tam, "hidden")
                    TagSet(Character mira, "soaked")
                    TagSet(Character mira, "hidden") ]

              let next =
                  (sequelOf (closedBook events "Netta Crane ran, Old Tam hid, and Oriel Vane was held." [])).World

              Expect.isEmpty next.Characters[netta.Id].Tags "Netta has run far enough"
              Expect.isTrue (World.canWalk next.Characters[netta.Id]) "and may come to the party"
              Expect.equal next.Characters[foe.Id].Tags (set [ "captive" ]) "a prisoner is held still"
              Expect.isFalse (Dangers.mayThreaten next.Characters[foe.Id]) "and is no danger"
              Expect.equal next.Characters[tam].Tags (set [ "hidden" ]) "who hides is not shown"
              Expect.isEmpty next.Characters[mira].Tags "a week has dried the hero"
          }

          test
              "a companion who waits is one of the party in the next book: rested as they are, and nobody from the past" {
              let cave = LocationId "ledge-cave"

              let joins =
                  played [ JoinParty(tam, "fighter") ]
                  |> List.map (function
                      | CompanionJoined who ->
                          CompanionJoined
                              { who with
                                  Visual = "a broad man in oilskins"
                                  Description = "slow to speak, quick to laugh" }
                      | event -> event)

              let joined = Evolve.fold world joins

              let away =
                  joins
                  @ [ WaitSet(tam, Some world.PartyLocation)
                      TagSet(Character tam, "hidden")
                      // A spell that was on them as the party went.
                      ArmorClassSet(tam, joined.Characters[tam].ArmorClass + 2)
                      PartyMoved(cave, world.Party) ]

              let sequel = sequelOf (closedBook away "Old Tam waited." [])
              let next = sequel.World
              let there = next.Characters[tam]
              Expect.isTrue (World.isAway next there) "waits on"
              Expect.isEmpty there.Tags "they hide no more than a hero does"
              Expect.equal there.Description joined.Characters[tam].Description "their own description"
              Expect.equal there.ArmorClass joined.Characters[tam].ArmorClass "and no spell on them"
              Expect.equal (Evolve.fold Evolve.empty sequel.Setup) next "fold is state"

              match (Sequel.pick 1UL [] sequel).Thread with
              | Some(Sequel.Person(who, _)) ->
                  Expect.notEqual who tam "the plan would have them on the first page, where they are not"
              | _ -> ()

              // Back over the long road they are of the party again, once.
              let started = Sequel.startingAt (Sequel.wayside sequel) sequel
              let opened = Evolve.fold Evolve.empty started.Setup

              // The book ended in the cave, one step from where they wait.
              let near = Evolve.fold opened (Escorted.moves [] opened cave)
              Expect.isTrue (World.isAway near near.Characters[tam]) "still a step away"
              let back = Evolve.fold near (Escorted.moves [] near world.PartyLocation)
              Expect.equal back.Party (world.Party @ [ tam ]) "together again"
              Expect.equal (Invariants.check near back) [] "invariants"
              Expect.isEmpty back.Waiting "and the wait is over"
          }

          test "a weapon thrown on the last page is in the hero's hand in the next book (#582)" {
              let hero, blade =
                  world.Party
                  |> List.collect (fun id -> World.itemsHeldBy id world |> List.map (fun item -> id, item))
                  |> List.find (fun (id, item) -> item.Kind.IsWeapon && world.Characters[id].Equipped.Contains item.Id)

              let thrown = [ WeaponThrown blade.Id; ItemTransferred(blade.Id, InLocation world.PartyLocation) ]

              let next = (sequelOf (closedBook thrown "" [])).World
              Expect.equal next.Items[blade.Id].Holder (HeldBy hero) "back with its owner"
              Expect.isTrue (next.Characters[hero].Equipped.Contains blade.Id) "and ready"
          }

          test "what a known person fights with goes on with them, though no page named it (#582)" {
              let club =
                  { (Seq.head world.Items.Values) with
                      Id = ItemId "boathook"
                      Name = "Boathook"
                      Holder = HeldBy tam }

              let made = [ ItemCreated club; TookUp(tam, OwnThing.Thing club.Id) ]
              let next = (sequelOf (closedBook [] "Old Tam waited." made)).World
              Expect.isTrue (next.Items.ContainsKey club.Id) "the boathook is there"

              Expect.equal
                  (Evolve.fold Evolve.empty (sequelOf (closedBook [] "Old Tam waited." made)).Setup)
                  next
                  "fold is state"
          }

          test "a foe the party had XP for pays none in the next book (#582)" {
              let next = sequelOf (closedBook [ FoesPaid [ tam ] ] "" [])
              Expect.isTrue (next.World.Characters.ContainsKey tam) "Old Tam goes on"
              Expect.equal next.World.PaidFoes (Set.singleton tam) "paid once"
              Expect.isEmpty (Xp.awardFightXp next.World [ tam ]) "no XP again"
              Expect.equal (Evolve.fold Evolve.empty next.Setup) next.World "fold is state"
          }

          test
              "a known person keeps the weapon no page named; an unmet holder of a known thing stays a secret until this book names them" {
              let here = world.PartyLocation

              let thing name holder : Item =
                  { (Seq.head world.Items.Values) with
                      Id = ItemId(Slug.ofName name)
                      Name = name
                      Holder = holder }

              let club = thing "Boathook" (HeldBy(CharacterId "netta-crane"))

              let made =
                  [ CharacterCreated
                        { person "Netta Crane" here with
                            Equipped = Set.ofList [ club.Id ] }
                    ItemCreated club
                    CharacterCreated(person "Oriel Vane" here)
                    ItemCreated(thing "Salt Ledger" (HeldBy(CharacterId "oriel-vane")))
                    BoundSet(CharacterId "oriel-vane", true)
                    FactSet("vane", "Oriel Vane did it") ]

              let sequel = sequelOf (closedBook [] "Netta Crane speaks of the Salt Ledger." made)
              let next = sequel.World

              Expect.equal next.Items[club.Id].Holder club.Holder "the club"
              let oriel = CharacterId "oriel-vane"
              let opening = { blank with Events = sequel.Setup }
              let shows pages id = PlayersView.showsCharacter (PlayersView.seen pages "" next) id
              Expect.isTrue (PlayersView.showsItem (PlayersView.seen [ opening ] "" next) club.Id) "seen on her"
              Expect.isFalse (shows [ opening ] oriel) "still a secret"
              Expect.isEmpty sequel.Freed "nor named among those who were tied up"

              let named =
                  { blank with
                      Number = 1
                      Narration = "Oriel Vane steps out of the fog." }

              Expect.isTrue (shows [ opening; named ] oriel) "until a page of this book names them"
              Expect.isFalse (next.Facts.ContainsKey "vane") "not told of"
              Expect.equal (Invariants.check Evolve.empty next) [] "invariants"
          }

          test
              "a side quest and its hook stay behind; its quest goes on as an ordinary one, and its promised reward can be paid" {
              let job = QuestId "the-nephew"

              let sideBeat key turn reached : Beat =
                  { Key = BeatKey key
                    Act = 0
                    What = "it happens"
                    Lead = "the way there"
                    Turn = turn
                    Needs = []
                    Routes = []
                    Opened = None
                    Pushed = None
                    Reached = reached
                    Lost = None
                    Waits = None }

              let side: SideQuest =
                  { Key = SideKey "s1"
                    Hook = HookKey "h1"
                    Quest = job
                    Shape = Rescue
                    Stakes =
                      { Who = CastKey "s1k1"
                        Loses = "his nephew" }
                    HandIn = Some(ContactPerson tam)
                    Cast = []
                    Beats =
                      [ sideBeat "s1b1" false (Some 1)
                        sideBeat "s1b2" false (Some 1)
                        sideBeat "s1b3" true (Some 1)
                        sideBeat "s1b4" false None ]
                    Drafted = 1
                    Stage = SideRunning }

              let hook: Hook =
                  { Key = side.Hook
                    Title = "The nephew"
                    Goal = "Bring Pell home."
                    Holder = ContactPerson tam
                    Pay = Fair
                    Taken = None
                    Place = None }

              let taken =
                  [ QuestStarted
                        { Id = job
                          Title = hook.Title
                          Goal = hook.Goal
                          Status = Active
                          Notes = [] }
                    PromiseMade
                        { Id = PromiseId "old-tam-1"
                          From = tam
                          Amount = 20
                          Item = None
                          For = "bringing Pell home"
                          Made = world.Clock
                          Open = true } ]

              let plot =
                  [ HubJudged(world.PartyLocation, true)
                    HooksSeeded(world.PartyLocation, 1, [ hook ])
                    HookTaken(hook.Key, job, 1)
                    SideQuestDrafted side
                    QuestServed(Some side.Key, 1)
                    SideQuestReturning(side.Key, 1)
                    RegionOpened
                        { Name = "The Low Country"
                          Places = Set.ofList [ world.PartyLocation; LocationId "nowhere" ]
                          World = None
                          Weather = None }
                    ResidentsKnown
                        [ for name in [ world.Characters[tam].Name; "Rowan Pell" ] ->
                              { Name = name
                                People = None
                                Pronouns = None
                                Trade = "baker"
                                At = None
                                Land = "The Low Country" } ] ]

              // The way back is all that is left: the side quest waits when the book closes.
              let finished = Evolve.ofPages (closedBook taken "" plot)
              Expect.equal (finished.Hooks.Length, finished.Sides.Length) (1, 1) "in the first book"

              let next = (sequelOf (closedBook taken "" plot)).World
              Expect.equal (next.Hooks, next.Seeded, next.Sides) ([], Map.empty, []) "not carried"

              Expect.equal
                  next.Regions
                  [ { Name = "The Low Country"
                      Places = Set.singleton world.PartyLocation
                      World = None
                      Weather = None } ]
                  "the map is, without a place that is not (#365)"

              Expect.equal (next.Residents |> List.map _.Name) [ "Rowan Pell" ] "and who was not met there (#516)"
              Expect.equal (next.Hubs.TryFind world.PartyLocation) (Some true) "a hub stays one"
              Expect.isNone next.Serving "the new book starts with its own story"
              Expect.equal next.Quests[job].Status Active "the quest itself goes on"

              let owed = Promises.opened next |> List.exactlyOne
              let paid, _ = apply next [ PayPromise(owed.Id, next.Party.Head, owed.Amount, []) ]
              Expect.isEmpty (Promises.opened paid) "paid"

              Expect.equal
                  (paid.Characters[next.Party.Head].Purse - next.Characters[next.Party.Head].Purse)
                  owed.Amount
                  "the whole reward"

              // Killed by a round's dice, with no accepted op after it to record the lapse.
              let killed = closedBook (taken @ [ LifeChanged(tam, Dead) ]) "" plot
              Expect.isTrue (Evolve.ofPages killed).Promises.Head.Open "still marked open"
              Expect.isEmpty (sequelOf killed).World.Promises "ended with its promiser"
          }

          test
              "a week has passed: nobody is described as the last scene left them, the dead are buried, and no foe is with the party" {
              let bram = CharacterId "bram"
              let wolf = CharacterId "wolf"

              let events =
                  [ DescriptionUpdated(Character bram, "prone and bleeding in the mud")
                    LifeChanged(world.Party.Head, Dead)
                    ConditionAdded(world.Party.Head, Prone, None)
                    AttitudeChanged(wolf, Hostile) ]

              let finished = Evolve.ofPages (closedBook events "" [])
              Expect.equal finished.Characters[wolf].Location finished.PartyLocation "the wolf was here"

              let sequel = sequelOf (closedBook events "" [])
              let next = sequel.World
              Expect.equal next.Characters[bram].Description world.Characters[bram].Description "as first seen"

              let fallen = next.Characters[world.Party.Head]
              Expect.equal (sequel.Fallen |> List.map fst) [ fallen.Name ] "who fell"
              Expect.stringContains fallen.Description "buried" "in the grave"
              Expect.isEmpty fallen.Conditions "with nothing else to say of the body"
              Expect.equal fallen.Life Dead "still dead"

              Expect.equal
                  (Sequel.recall sequel)
                  $"A week had gone by since the events of \"Mill Ford\". {fallen.Name} had not lived to see them end, and lay buried at {finished.Locations[fallen.Location].Name}."
                  "code tells of it"

              let begun = (Sequel.startingAt (Sequel.wayside sequel) sequel).World
              Expect.notEqual begun.Characters[wolf].Location begun.PartyLocation "a week's travel from the wolf"
              Expect.notEqual begun.Weather world.Weather "and other weather"

              let shown = Sequel.scene (Sequel.pick 1UL [] sequel) begun
              Expect.equal (shown.Characters.Keys |> Set.ofSeq) (Set.ofList begun.Party) "only the party is there"
              Expect.equal (shown.Locations.Keys |> Seq.toList) [ begun.PartyLocation ] "and the new place"
          }

          test "whoever was left tied up is free in the next book, and the first page says so" {
              let tied = [ BoundSet(tam, true) ]
              let sequel = sequelOf (closedBook tied "" [])
              Expect.isFalse (World.isBound sequel.World sequel.World.Characters[tam]) "free"

              Expect.equal
                  (Sequel.recall sequel)
                  "A week had gone by since the events of \"Mill Ford\". The ropes on Old Tam had not held for so long."
                  "code tells of it"

              let freed = sequelOf (closedBook (tied @ [ BoundSet(tam, false) ]) "" [])
              Expect.isFalse ((Sequel.recall freed).Contains "ropes") "nothing of somebody set free before"
          }

          test "a prisoner whose name no page has told is called by their look at the top of the next book" {
              let prisoner =
                  { person "Oriel Vane" world.PartyLocation with
                      Kind = NonPlayer
                      Visual = "a tall woman with a grey braid" }

              let events = [ CharacterCreated prisoner; BoundSet(prisoner.Id, true) ]
              let pages = closedBook events "She sits against the wall, her hands tied." []
              let called = (Strangers.ofPages pages).Called[prisoner.Id]
              Expect.isFalse (called.Contains "Oriel") "a stranger to the players"
              let told = Sequel.recall (sequelOf pages)
              Expect.stringContains told $"The ropes on {called} had not held" "by their look"
              Expect.isFalse (told.Contains "Oriel" || told.Contains "Vane") "and not by the name"
          }

          test "a stranger is one in the next book and the one after it, until a page tells the name" {
              let hidden =
                  { person "Oriel Vane" world.PartyLocation with
                      Kind = NonPlayer
                      Visual = "a tall woman with a grey braid" }

              let owes =
                  PromiseMade
                      { Id = Promises.nextId world hidden.Id
                        From = hidden.Id
                        Amount = 20
                        Item = None
                        For = "the ferry"
                        Made = world.Clock
                        Open = true }

              let first = sequelOf (closedBook [ CharacterCreated hidden; owes ] "She nods at the river." [])
              Expect.equal (Evolve.fold Evolve.empty first.Setup) first.World "fold is state"

              let meets =
                  [ CharacterMoved(hidden.Id, (Sequel.startingAt (Sequel.wayside first) first).World.PartyLocation) ]

              let quiet = nextBook first meets "A tall woman comes in." []
              let opening = Strangers.ofPages (List.truncate 1 quiet)
              Expect.isFalse (opening.Called[hidden.Id].Contains "Oriel") "by the look, before they are met again"

              Expect.isFalse
                  ((Strangers.veil opening "Oriel Vane still owes 20 gold.").Contains "Oriel")
                  "in every line"

              Expect.isTrue ((Strangers.ofPages quiet).Called.ContainsKey hidden.Id) "and after"

              let third = thirdOf quiet
              let last = nextBook third [] "" []
              Expect.isTrue ((Strangers.ofPages last).Called.ContainsKey hidden.Id) "in the third book too"

              let told = nextBook first meets "\"I am Oriel Vane,\" she says." []
              Expect.isEmpty (Strangers.ofPages told).Called "a page told the name"
              let after = nextBook (thirdOf told) [] "" []
              Expect.isEmpty (Strangers.ofPages after).Called "and it stays told"

              Expect.isEmpty
                  (Strangers.ofPages (nextBook (sequelOf (closedBook [] "" [])) [] "" [])).Called
                  "nobody else is one"
          }

          test
              "a name the players have read stays as it was written in the next book, and is not said to be the stranger's" {
              let hidden =
                  { person "Oriel Vane" world.PartyLocation with
                      Kind = NonPlayer
                      Visual = "a tall woman with a grey braid" }

              // Heard of on one page, met on the next.
              let pages =
                  match closedBook [ CharacterCreated hidden ] "She nods at the river." [] with
                  | [ first; last ] ->
                      [ { first with
                            Narration = "\"Find Oriel Vane,\" says the ferryman." }
                        last ]
                  | _ -> failtest "two pages"

              let line = "Find Oriel Vane."
              Expect.equal (Strangers.veil (Strangers.ofPages pages) line) line "in the first book"
              let next = Strangers.ofPages (nextBook (sequelOf pages) [] "" [])
              Expect.isTrue (next.Called.ContainsKey hidden.Id) "a stranger still"
              Expect.equal (Strangers.veil next line) line "and the errand reads as it did"
          }

          test
              "somebody known by name alone keeps it in the next book, and is a stranger once the party stands before them" {
              let away =
                  { person "Oriel Vane" (LocationId "ledge-cave") with
                      Kind = NonPlayer
                      Visual = "a tall woman with a grey braid" }

              let first = sequelOf (closedBook [ CharacterCreated away ] "They speak of Oriel Vane in the inn." [])
              Expect.isEmpty (Strangers.ofPages (nextBook first [] "" [])).Called "they know whom they mean"
              let third = thirdOf (nextBook first [] "" [])
              Expect.isEmpty (Strangers.ofPages (nextBook third [] "" [])).Called "and in the third book"
              let inn = (Sequel.startingAt (Sequel.wayside first) first).World.PartyLocation

              let met =
                  Strangers.ofPages (nextBook first [ CharacterMoved(away.Id, inn) ] "A tall woman comes in." [])

              Expect.isTrue (met.Called.ContainsKey away.Id) "nobody says that this is she"

              Expect.equal
                  (Strangers.veil met "Oriel Vane is feared.")
                  "Oriel Vane is feared."
                  "the name stays as written"
          }

          test "what has gone from a pack is gone in the next books too, and a torch of the last book is out" {
              let pack: Item =
                  { Id = ItemId "bram-pack"
                    Name = "Explorer's Pack"
                    Description = ""
                    Kind = Gear
                    Holder = HeldBy(CharacterId "bram")
                    Quantity = 1
                    Tags = Set.empty }

              let first =
                  sequelOf (
                      closedBook
                          [ ItemCreated pack; PackUsed(pack.Id, "torches", 10); PackUsed(pack.Id, "oil", 1) ]
                          ""
                          []
                  )

              Expect.equal (Evolve.fold Evolve.empty first.Setup) first.World "page 0 makes that world"
              Expect.isFalse (Packs.holds first.World pack |> List.contains "torches") "no torch, and none burns"
              let third = thirdOf (nextBook first [ PackUsed(pack.Id, "rations", 3) ] "" [])
              let told = Packs.told third.World pack
              Expect.isFalse (told |> List.exists _.Contains("torch")) "none in the third"
              Expect.contains told "oil (1 flask)" "oil"
              Expect.contains told "7 rations" "rations"
          }

          test "somebody made out of sight is a stranger when the next book brings them" {
              let away =
                  { person "Oriel Vane" (LocationId "ledge-cave") with
                      Kind = NonPlayer
                      Visual = "a tall woman with a grey braid" }

              let pages = closedBook [ CharacterCreated away ] "Rain on the river." []
              Expect.isEmpty (Strangers.ofPages pages).Called "nobody has met them"
              let first = sequelOf pages

              // They would come first of all whom the party knows, as a friend.
              let friend =
                  sequelOf (closedBook [ CharacterCreated { away with Attitude = Friendly } ] "Rain on the river." [])

              match (Sequel.pick 1UL [] friend).Thread with
              | Some(Sequel.Person(who, _)) -> Expect.notEqual who away.Id "nobody whom the party knows comes back"
              | _ -> ()

              let inn = (Sequel.startingAt (Sequel.wayside first) first).World.PartyLocation
              let met = nextBook first [ CharacterMoved(away.Id, inn) ] "A tall woman comes in." []
              Expect.isTrue ((Strangers.ofPages met).Called.ContainsKey away.Id) "by their look"
          }

          test "somebody whom the party never met is from the book that made them, however many books ago" {
              let oriel = person "Oriel Vane" world.PartyLocation

              let ledger =
                  { Seq.head world.Items.Values with
                      Id = ItemId "salt-ledger"
                      Name = "Salt Ledger"
                      Holder = HeldBy oriel.Id }

              let made = [ CharacterCreated oriel; ItemCreated ledger ]
              let first = sequelOf (closedBook [] "They speak of the Salt Ledger." made)
              let unmet = "someone from \"Mill Ford\" the party never met"
              Expect.equal first.World.Characters[oriel.Id].Concept unmet "in the second book"
              let third = thirdOf (nextBook first [] "They speak of the Salt Ledger." [])
              Expect.equal third.World.Characters[oriel.Id].Concept unmet "and in the third"
              let met = thirdOf (nextBook first [] "Oriel Vane holds the Salt Ledger." [])

              Expect.equal
                  met.World.Characters[oriel.Id].Concept
                  "someone the party knows from \"Mill Ford, book 2\""
                  "met in the second"
          }

          test "a companion who waits through two books is still who they are" {
              let away =
                  (played [ JoinParty(tam, "fighter") ]
                   |> List.map (function
                       | CompanionJoined who ->
                           CompanionJoined
                               { who with
                                   Concept = "a smuggler who lost his boat" }
                       | event -> event))
                  @ [ WaitSet(tam, Some world.PartyLocation); PartyMoved(LocationId "ledge-cave", world.Party) ]

              let joined = (Evolve.fold world away).Characters[tam]
              let first = sequelOf (closedBook away $"Old Tam waited: {joined.Concept}." [])
              Expect.equal first.World.Characters[tam].Concept joined.Concept "a page told it"
              let third = thirdOf (nextBook first [] "" [])
              Expect.equal third.World.Characters[tam].Concept joined.Concept "and the first page of the second kept it"
              Expect.isTrue (World.isAway third.World third.World.Characters[tam]) "waits on"

              // Back over both long roads: the third inn, the second, the cave where the first book ended, and he.
              let started = Sequel.startingAt (Sequel.wayside third) third
              let second = third.World.PartyLocation

              let back =
                  [ second; LocationId "ledge-cave"; world.PartyLocation ]
                  |> List.fold
                      (fun (now: World) place ->
                          Expect.isTrue (World.isAway now now.Characters[tam]) "not there yet"

                          Expect.exists
                              now.Locations[now.PartyLocation].Exits
                              (fun way -> way.To = place)
                              "a way there"

                          Evolve.fold now (Escorted.moves [] now place))
                      (Evolve.fold Evolve.empty started.Setup)

              Expect.contains back.Party tam "together again"
          }

          test "a job's pay that is still owed is no pay of a job of the next book" {
              let hook: Hook =
                  { Key = HookKey "h1"
                    Title = "The Lost Ferry"
                    Goal = "raise the ferry"
                    Holder = ContactPerson tam
                    Pay = Fair
                    Taken = None
                    Place = None }

              let pay =
                  { Id = PromiseId "old-tam-job-h1"
                    From = tam
                    Amount = 20
                    Item = None
                    For = "the job \"The Lost Ferry\""
                    Made = world.Clock
                    Open = true }

              Expect.isTrue (JobPayment.isPayOf tam hook pay.Id) "the pay of the first book's first job"
              let events = [ HooksSeeded(world.PartyLocation, 1, [ hook ]); PromiseMade pay; PromisePaid(pay.Id, 5) ]
              let next = sequelOf (closedBook events "" [])
              let owed = List.exactlyOne next.World.Promises
              Expect.equal (owed.Amount, owed.For) (15, pay.For) "owed still"
              Expect.isFalse (JobPayment.isPayOf tam hook owed.Id) "the next book's first job is another"
              Expect.equal (next.World.PaidHere.TryFind owed.Id) (Some 5) "with the part paid"
              Expect.equal (Evolve.fold Evolve.empty next.Setup) next.World "fold is state"
          }

          test "what each of three books does to the party is told once and kept" {
              let mira, bram = CharacterId "mira", CharacterId "bram"
              let hero = world.Characters[mira]

              let owes =
                  { Id = Promises.nextId world tam
                    From = tam
                    Amount = 20
                    Item = None
                    For = "the ferry"
                    Made = world.Clock
                    Open = true }

              let held (world: World) who = World.itemsHeldBy who world |> List.map _.Id |> Set.ofList

              // Book one: Bram dies, Mira is hurt and richer, and part of a debt is paid.
              let first =
                  sequelOf (
                      closedBook
                          [ LifeChanged(bram, Dead)
                            GoldChanged(mira, 7)
                            XpGained(mira, 300)
                            LevelGained(mira, 2, { hero.Hp with Current = 9; Max = 15 })
                            ConditionAdded(mira, Condition.Poisoned, None)
                            PromiseMade owes
                            PromisePaid(owes.Id, 8)
                            AttitudeChanged(tam, Friendly) ]
                          ""
                          []
                  )

              Expect.stringContains
                  (Sequel.recall first)
                  "Bram had not lived to see them end"
                  "the first page tells of him"

              let two = first.World.Characters[mira]
              Expect.equal (two.Purse, two.Level, two.Xp) (hero.Purse + 7, 2, hero.Xp + 300) "as she earned"
              Expect.equal (held first.World bram) (held world bram) "his things lie with him"

              // Book two: some more of the debt is paid, and Old Tam is tied up over the rest.
              let book = nextBook first [ PromisePaid(owes.Id, 5); GoldChanged(mira, 5); BoundSet(tam, true) ] "" []

              let third = thirdOf book
              let three = third.World.Characters[mira]
              Expect.equal (three.Purse, three.Level, three.Xp) (hero.Purse + 12, 2, hero.Xp + 300) "nothing twice"
              Expect.isEmpty three.Conditions "well again"
              Expect.isNonEmpty (held world mira) "she has things"

              Expect.equal
                  (held third.World mira)
                  (held world mira)
                  "a thing that a job gave her too, which nothing marks"

              Expect.equal third.World.Characters[tam].Attitude Friendly "a feeling lasts"
              let left = List.exactlyOne third.World.Promises
              Expect.equal (left.Amount, third.World.PaidHere.TryFind left.Id) (7, Some 13) "both parts are paid"
              Expect.isEmpty third.Fallen "nobody died in the second book"
              Expect.equal third.World.Characters[bram].Life Dead "and Bram is dead still"
              Expect.equal (held third.World bram) (held world bram) "with his things"

              Expect.equal
                  (Sequel.recall third)
                  "A week had gone by since the events of \"Mill Ford, book 2\". The ropes on Old Tam had not held for so long."
                  "only the second book's own news"

              Expect.equal (Evolve.fold Evolve.empty third.Setup) third.World "fold is state"
              Expect.isEmpty (Invariants.check Evolve.empty third.World) "invariants"
          }

          test "whoever still owes for the last book pays for a job of this one" {
              let hook key taken : Hook =
                  { Key = HookKey key
                    Title = "The Old Mill"
                    Goal = "mend the mill wheel"
                    Holder = ContactPerson tam
                    Pay = Fair
                    Taken = taken
                    Place =
                      Some
                          { At = world.PartyLocation
                            Why = "They need it."
                            Done = "it turns"
                            Wants = []
                            Really = "Nothing."
                            Against = tam
                            Stood = true
                            Doubted = false
                            Told = true
                            Carried = None
                            Fetch = None
                            Thing = None
                            Shown = ""
                            InView = false } }

              // The debt of the first book: the pay of its first job, or a promise in words.
              for debt in [ "old-tam-job-h1"; "old-tam-1" ] do
                  let owes =
                      PromiseMade
                          { Id = PromiseId debt
                            From = tam
                            Amount = 20
                            Item = None
                            For = "the ferry"
                            Made = world.Clock
                            Open = true }

                  let first =
                      sequelOf (closedBook [ HooksSeeded(world.PartyLocation, 1, [ hook "h1" None ]); owes ] "" [])

                  for key in [ "h1"; "h2" ] do
                      let quest = QuestId "the-old-mill"

                      let taken =
                          [ HooksSeeded(world.PartyLocation, 0, [ hook key None ])
                            QuestStarted
                                { Id = quest
                                  Title = "The Old Mill"
                                  Goal = "mend the mill wheel"
                                  Notes = []
                                  Status = Active }
                            HookTaken(HookKey key, quest, 1) ]

                      let pages =
                          (nextBook first taken "" [] |> List.map (fun page -> { page with Arced = None }))
                          @ [ { blank with
                                  Number = 2
                                  Events = [ QuestEnded(quest, Completed "it turns") ] } ]

                      let sum = SideQuests.gold (Evolve.ofPages pages) Fair

                      match JobPayment.after pages with
                      | [ PromiseMade pay ] ->
                          Expect.equal (pay.From, pay.Amount) (tam, sum) $"{debt}, {key}: the pay of the new job"
                          let after = Evolve.fold (Evolve.ofPages pages) [ PromiseMade pay ]

                          Expect.equal
                              (Promises.opened after |> List.map _.Amount |> List.sort)
                              [ sum; 20 ]
                              "beside the old debt"
                      | other -> failtest $"{debt}, {key}: {other}"
          }

          test "a note in the chronicle takes no more than its own sentence out of the tale" {
              let account = "They came to the mill. Still in plain view: a broken wheel. Mira mended it. They slept."

              let pages =
                  closedBook [] "" []
                  |> List.map (fun page ->
                      if page.Number = 1 then
                          { page with
                              Chronicle =
                                  Some
                                      { From = 0
                                        ThesePages = ""
                                        WholeStory = account } }
                      else
                          page)

              Expect.equal
                  ((sequelOf pages).Tale |> List.map _.Replace("In the earlier book \"Mill Ford\": ", ""))
                  [ "They came to the mill."; "Mira mended it."; "They slept." ]
                  "what happened after it stays"
          }

          test "code's notes to the storyteller are no part of the tale, also where the chronicle has them" {
              let account = "They slept badly. But nobody gets a night's sleep: it is too soon after the last one."

              let pages =
                  closedBook [] "" []
                  |> List.map (fun page ->
                      if page.Number = 1 then
                          { page with
                              Chronicle =
                                  Some
                                      { From = 0
                                        ThesePages = ""
                                        WholeStory = account } }
                      else
                          page)

              Expect.equal
                  (sequelOf pages).Tale
                  [ "In the earlier book \"Mill Ford\": They slept badly."
                    "In the earlier book \"Mill Ford\": Nobody gets a night's sleep." ]
                  "the news without the note"
          }

          test "a band stays a band in the next book, once its first page is written" {
              let one name =
                  { person name world.PartyLocation with
                      Kind = NonPlayer
                      Attitude = Hostile }

              let first, second = one "Marsh Reavers", one "Second Reaver"

              let band =
                  { Called = first.Name
                    Leader = first.Id
                    LeaderCalled = "Reaver Captain"
                    Others = [ second.Id ]
                    HungBack = false }

              let events = [ CharacterCreated first; CharacterCreated second; BandGathered band ]
              let words = "The Reaver Captain and the Second Reaver of the Marsh Reavers ran."
              let sequel = sequelOf (closedBook events words [])
              Expect.equal sequel.World.Bands [ band ] "carried"
              Expect.equal (Evolve.fold Evolve.empty sequel.Setup) sequel.World "and page 0's events make it"
          }

          test
              "a promise half paid keeps the part paid, so the rest takes the purse of the whole sum in the next book too (#354)" {
              let promise =
                  { Id = Promises.nextId world tam
                    From = tam
                    Amount = 20
                    Item = None
                    For = "for the wolf's death"
                    Made = world.Clock
                    Open = true }

              let sequel = sequelOf (closedBook [ PromiseMade promise; PromisePaid(promise.Id, 8) ] "" [])
              let owed = sequel.World.Promises |> List.exactlyOne
              Expect.equal owed.Amount 12 "the rest is owed"
              Expect.equal (sequel.World.PaidHere.TryFind promise.Id) (Some 8) "and the part paid is known"
              Expect.equal (Evolve.fold Evolve.empty sequel.Setup) sequel.World "fold is state"
              let settled = Evolve.fold sequel.World [ PromiseKept owed.Id ]
              Expect.equal (settled.PaidHere.TryFind promise.Id) (Some 20) "the whole sum, as the purse holds"
          }

          test "a stop on the road back does not put the new book's first place in the old land (#365)" {
              let land =
                  RegionOpened
                      { Name = "The Low Country"
                        Places = Set.singleton world.PartyLocation
                        World = None
                        Weather = None }

              let sequel = sequelOf (closedBook [] "" [ land ])
              let begun = (Sequel.startingAt (Sequel.wayside sequel) sequel).World
              let start, old = begun.PartyLocation, world.PartyLocation
              let stop = LocationId "a-stop"

              let way toward : Exit =
                  { To = toward
                    Label = "the road"
                    Tags = Set.empty }

              let after =
                  Evolve.fold
                      begun
                      [ LocationCreated
                            { begun.Locations[start] with
                                Id = stop
                                Name = "A stop"
                                Exits = []
                                Tags = Set.singleton World.roadside }
                        ExitAdded(old, way stop)
                        ExitAdded(stop, way old)
                        ExitAdded(stop, way start)
                        ExitAdded(start, way stop) ]

              let landOf place = World.regionOf place after |> Option.map _.Name
              Expect.equal (landOf stop) (Some "The Low Country") "the stop is of the land its road leaves"
              Expect.isNone (landOf start) "the first place is a week away from it"
          }

          test "a look written for someone lasts; what a page said of them before or after it does not" {
              let tamIs = Character tam

              let events =
                  [ DescriptionUpdated(tamIs, "shivering by the fire")
                    LookWritten(tamIs, "a bent old man with one white eye", "shivering by the fire")
                    DescriptionUpdated(tamIs, "asleep") ]

              let next = (sequelOf (closedBook events "" [])).World.Characters[tam]
              Expect.equal next.Description "a bent old man with one white eye" "the written look"
              Expect.equal next.Visual "a bent old man with one white eye" "and drawn so"
          }

          test "someone outside the party is described by their look, and not by what they were about when last seen" {
              let scene =
                  "A frantic man with white-knuckled hands hunches over a bloodied, empty crate near a slick ferry landing, scrubbing at the salt."

              let described events = (sequelOf (closedBook events "" [])).World.Characters[tam].Description

              Expect.equal
                  (described [ DescriptionUpdated(Character tam, scene) ])
                  world.Characters[tam].Visual
                  "his look"

              Expect.equal (described [ LookWritten(Character tam, scene, scene) ]) "" "a scene in place of a look"
          }

          test "the web of links goes on, with who knows of each, but not a link to someone left out" {
              let node name = Node.Entity(Character(CharacterId name))

              let link kind from toward =
                  { From = from
                    Kind = kind
                    To = toward }

              let guild =
                  { Id = FactionId "ferry-guild"
                    Name = "Ferry Guild" }

              let record (link: Link) knownBy =
                  { Link = link
                    Holds = true
                    KnownBy = knownBy |> List.map CharacterId |> Set.ofList
                    Supposed = Set.empty }

              let member' = link LinkKind.MemberOf (node "old-tam") (Node.Faction guild.Id)
              let feud = link LinkKind.HostileTo (node "old-tam") (node "oriel-vane")

              let made =
                  [ CharacterCreated(person "Oriel Vane" world.PartyLocation)
                    FactionFounded guild
                    LinkChanged(record member' [ "old-tam"; "mira"; "oriel-vane" ], LinkCause.Made)
                    LinkChanged(record feud [ "old-tam" ], LinkCause.Made) ]

              let sequel = sequelOf (closedBook [] "" made)
              Expect.equal sequel.World.Links [ record member' [ "old-tam"; "mira" ] ] "one link, known by those kept"
              Expect.isTrue (sequel.World.Factions.ContainsKey guild.Id) "the guild"
              Expect.equal (Evolve.fold Evolve.empty sequel.Setup) sequel.World "fold is state"
              Expect.isEmpty (Invariants.check Evolve.empty sequel.World) "invariants"
          }

          test "what the arc made and no page named is left out; one who was named goes on without the secret role" {
              let here = world.PartyLocation

              let made =
                  [ CharacterCreated(person "Oriel Vane" here)
                    CharacterCreated(person "Netta Crane" here)
                    FactSet("vane", "Oriel Vane did it") ]

              let next = (sequelOf (closedBook [] "Netta Crane waves from the boat." made)).World
              Expect.isFalse (next.Characters.ContainsKey(CharacterId "oriel-vane")) "never met"
              Expect.isFalse (next.Facts.ContainsKey "vane") "nor a fact that names them"

              Expect.equal
                  next.Characters[CharacterId "netta-crane"].Concept
                  "someone the party knows from \"Mill Ford\""
                  "met: the role is gone"
          }

          test "someone picked from the library whom the party met keeps their back story and way of talking (#343)" {
              let given name =
                  { Name = name
                    Pronouns = None
                    Role = "a ferrywoman (a ranger)"
                    Look = None
                    Talk = Some "Never says please."
                    Sheet = None }

              let here = world.PartyLocation
              let netta, oriel = given "Netta Crane", given "Oriel Vane"

              let made =
                  [ netta; oriel ]
                  |> List.map (fun one ->
                      CharacterCreated
                          { person one.Name here with
                              Concept = one.Role })

              let pages =
                  match closedBook [] "Netta Crane waves from the boat." made with
                  | first :: rest ->
                      { first with
                          Events = first.Events @ [ PeopleGiven [ netta; oriel ] ] }
                      :: rest
                  | [] -> failtest "no pages"

              // A plan drafted only now (the first try failed) must still have them, though the story has made them.
              Expect.equal (StoryArc.askedPeople (Evolve.ofPages pages)) [ netta; oriel ] "asked for in their own book"

              let sequel = sequelOf pages
              let next = sequel.World
              Expect.equal next.KeptPeople [ netta ] "the one they met, and not the one they never did"
              Expect.equal next.Characters[CharacterId "netta-crane"].Concept netta.Role "who the player says they are"
              Expect.isEmpty (StoryArc.askedPeople next) "but the new arc need not have them"
              Expect.equal (Evolve.fold Evolve.empty sequel.Setup) next "fold is state"
          }

          test "a companion the arc made goes on as one, and may still leave (#224)" {
              let netta = person "Netta Crane" world.PartyLocation

              let joined =
                  { netta with
                      Kind = PlayerCharacter
                      Class = Some "ranger"
                      StatBlock = None
                      Joined = Some(GameTime 600)
                      Brought = Some(Set.ofList [ ItemId "longbow" ])
                      Attacks = []
                      Concept = "a ranger who joined the party" }

              let first, last =
                  match closedBook [ CompanionJoined joined ] "Netta Crane walks with them." [] with
                  | [ first; last ] -> first, last
                  | _ -> failwith "two pages"

              let sequel =
                  sequelOf
                      [ { first with
                            Arced = Some [ CharacterCreated netta ] }
                        last ]

              let carried = sequel.World.Characters[netta.Id]
              Expect.contains sequel.World.Party netta.Id "in the party"
              Expect.equal (carried.Joined, carried.Brought) (joined.Joined, joined.Brought) "as a companion"
              Expect.equal carried.Concept "a ranger" "their plain work, which no page needs to tell (#582)"
              Expect.isEmpty (Companions.leaveProblems sequel.World carried) "free to leave"
              Expect.equal (Evolve.fold Evolve.empty sequel.Setup) sequel.World "fold is state"
              Expect.isEmpty (Invariants.check Evolve.empty sequel.World) "invariants"
          }
          test "a new story in a world is told apart from those told there: only new ones are asked about (#482)" {
              let threats = Sequel.threats
              let opened events = { blank with Events = events }
              let unread () = failtest "read again"
              let another = { arc with Throughline = "another" }

              Expect.equal (Sequel.told []) Sequel.noneTold "none before"

              Expect.equal
                  (Sequel.told [ opened [], (fun () -> None) ])
                  Sequel.noneTold
                  "one with no plan counts for nothing"

              let told =
                  Sequel.told
                      [ opened [ SequelBegan(threats[4], [ threats[9] ], "") ], unread
                        opened [], (fun () -> Some another)
                        opened [ TroublePicked(threats[1], [ threats[0] ]) ], unread
                        opened [], unread ]

              Expect.equal
                  told
                  { Known = [ threats[4]; threats[1]; threats[0] ]
                    Unknown = [ another ] }
                  "back to the newest story that holds the kinds of all before it"

              let many = Sequel.told (List.replicate 5 (opened [], (fun () -> Some arc)))
              Expect.equal many.Unknown.Length 3 "few are asked about, for the player waits"
          }

          test "the trouble of a new story is of no kind told in its world, until all have been (#482)" {
              let picked had = [ for seed in 0UL .. 59UL -> fst (Sequel.pickTrouble seed had) ] |> Set.ofList
              let threats = Sequel.threats
              Expect.equal (picked []) (Set.ofList threats) "any"

              Expect.equal
                  (picked [ "a forbidden rite" ])
                  (Set.ofList (List.except [ "a forbidden rite"; "a curse or the restless dead" ] threats))
                  "nor one alike"

              Expect.equal (picked threats) (set [ List.last threats ]) "all told: the one told longest ago"

              Expect.equal
                  (snd (Sequel.pickTrouble 1UL [ "a sickness"; "a sickness" ]))
                  [ "a sickness" ]
                  "each kept once"
          }
          test "a book after a story whose trouble was picked has none picked that way (#482)" {
              match closedBook [] "" [] with
              | first :: rest ->
                  let pages =
                      { first with
                          Events = first.Events @ [ TroublePicked("a sickness", []) ] }
                      :: rest

                  Expect.equal (Evolve.ofPages pages).Trouble (Some "a sickness") "the story's own"
                  let sequel = sequelOf pages
                  Expect.isNone sequel.World.Trouble "not the next book's"
                  Expect.equal (Evolve.fold Evolve.empty sequel.Setup) sequel.World "fold is state"
              | [] -> failtest "no pages"
          } ]
