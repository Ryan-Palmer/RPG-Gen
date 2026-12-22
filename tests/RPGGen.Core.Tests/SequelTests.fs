/// The next book after a closed one (#223, docs/design/sequel-books.md): what its page 0 makes is exactly the carried
/// world, what carries over and what does not, and nothing the players never met is shown.
module RPGGen.Core.Tests.SequelTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private blank: Page =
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
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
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
      Closed = None }

/// A closed book whose one turn page's events are `events`, its words `narration`; `made`: what its arc made after it.
let private closedBook (events: Event list) (narration: string) (made: Event list) =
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
                        ChangeGold(CharacterId "mira", 500)
                        AwardXp("deeds", High) ]

              let before = Evolve.fold world events
              let sequel = sequelOf (closedBook events "" [])
              let next = sequel.World
              Expect.equal next.Party world.Party "the same party, in order"

              for id in world.Party do
                  let was, now = before.Characters[id], next.Characters[id]
                  Expect.equal now.Gold was.Gold "gold"
                  Expect.equal (now.Xp, now.Level) (was.Xp, was.Level) "xp and level"
                  Expect.equal now.Hp.Current now.Hp.Max "whole"
                  Expect.isEmpty now.Conditions "nothing in effect"

              Expect.equal next.Items before.Items "every thing where it was"
              Expect.equal next.PartyLocation before.PartyLocation "the same place"
              let days clock = World.minutes clock / 1440
              Expect.equal (days next.Clock - days before.Clock) 7 "a week"
              Expect.equal (World.minutes next.Clock % 1440) (8 * 60) "in the morning"
          }

          test "the finished book's arc and notebook stay behind; its story is told in lines of lore" {
              let sequel = sequelOf (closedBook [] "" [])
              Expect.isNone sequel.World.Arc "no arc"

              Expect.equal
                  sequel.World.Lore
                  [ "In the earlier book \"Mill Ford\": They came to the cliff."
                    "In the earlier book \"Mill Ford\": They found the ferry." ]
                  "told, a line for each page"

              Expect.equal (sequel.Throughline, sequel.Ending) (arc.Throughline, arc.Ending) "for the arc writer"

              Expect.isFalse
                  (sequel.World.Lore |> List.exists _.Contains(arc.Throughline))
                  "the settled secret is not lore"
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
                    FactSet("vane", "Oriel Vane did it") ]

              let sequel = sequelOf (closedBook [] "Netta Crane speaks of the Salt Ledger." made)
              let next = sequel.World

              Expect.equal next.Items[club.Id].Holder club.Holder "the club"
              let oriel = CharacterId "oriel-vane"
              let opening = { blank with Events = sequel.Setup }
              let shows pages id = PlayersView.showsCharacter (PlayersView.seen pages "" next) id
              Expect.isTrue (PlayersView.showsItem (PlayersView.seen [ opening ] "" next) club.Id) "seen on her"
              Expect.isFalse (shows [ opening ] oriel) "still a secret"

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
                    Lost = None }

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
                    Taken = None }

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
                          Cp = 2000
                          Item = None
                          For = "bringing Pell home"
                          Made = world.Clock
                          Open = true } ]

              let plot =
                  [ HooksSeeded(world.PartyLocation, 1, [ hook ])
                    HookTaken(hook.Key, job, 1)
                    SideQuestDrafted side
                    QuestServed(Some side.Key, 1)
                    SideQuestReturning(side.Key, 1) ]

              // The way back is all that is left: the side quest waits when the book closes.
              let finished = Evolve.ofPages (closedBook taken "" plot)
              Expect.equal (finished.Hooks.Length, finished.Sides.Length) (1, 1) "in the first book"

              let next = (sequelOf (closedBook taken "" plot)).World
              Expect.equal (next.Hooks, next.Seeded, next.Sides) ([], Map.empty, []) "not carried"
              Expect.isNone next.Serving "the new book starts with its own story"
              Expect.equal next.Quests[job].Status Active "the quest itself goes on"

              let owed = Promises.opened next |> List.exactlyOne
              let paid, _ = apply next [ PayPromise(owed.Id, next.Party.Head, owed.Cp, []) ]
              Expect.isEmpty (Promises.opened paid) "paid"

              Expect.equal
                  (paid.Characters[next.Party.Head].Gold - next.Characters[next.Party.Head].Gold)
                  owed.Cp
                  "the whole reward"

              // Killed by a round's dice, with no accepted op after it to record the lapse.
              let killed = closedBook (taken @ [ LifeChanged(tam, Dead) ]) "" plot
              Expect.isTrue (Evolve.ofPages killed).Promises.Head.Open "still marked open"
              Expect.isEmpty (sequelOf killed).World.Promises "ended with its promiser"
          }

          test
              "a week has passed: nobody is described as the last scene left them, the dead are buried, and no foe stands over the party" {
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
              Expect.equal sequel.Fallen [ fallen.Name ] "who fell"
              Expect.stringContains fallen.Description "buried" "in the grave"
              Expect.isEmpty fallen.Conditions "with nothing else to say of the body"
              Expect.equal fallen.Life Dead "still dead"

              let place = next.Characters[wolf].Location
              Expect.notEqual place next.PartyLocation "the wolf has gone"
              Expect.isTrue (next.Locations.ContainsKey place) "to a place there is"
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

          test "a companion the arc made goes on as one, and may still leave (#224)" {
              let netta = person "Netta Crane" world.PartyLocation

              let joined =
                  { netta with
                      Kind = PlayerCharacter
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
              Expect.equal carried.Concept joined.Concept "known by the class, as before"
              Expect.isEmpty (Companions.leaveProblems sequel.World carried) "free to leave"
              Expect.equal (Evolve.fold Evolve.empty sequel.Setup) sequel.World "fold is state"
              Expect.isEmpty (Invariants.check Evolve.empty sequel.World) "invariants"
          } ]
