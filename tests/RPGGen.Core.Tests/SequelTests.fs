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

          test "the finished book's arc and notebook stay behind; its story is one line of lore" {
              let sequel = sequelOf (closedBook [] "" [])
              Expect.isNone sequel.World.Arc "no arc"

              Expect.equal
                  (List.last sequel.World.Lore)
                  "In the earlier book \"Mill Ford\": They came to the cliff. They found the ferry."
                  "told"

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
              "a known person keeps the weapon no page named; an unmet holder of a known thing is kept hidden, and never told of" {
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

              let next = (sequelOf (closedBook [] "Netta Crane speaks of the Salt Ledger." made)).World

              Expect.equal next.Items[club.Id].Holder club.Holder "the club"
              Expect.isFalse (next.Items[club.Id].Tags.Contains "hidden") "seen on her"
              Expect.isTrue (next.Characters[CharacterId "oriel-vane"].Tags.Contains "hidden") "kept hidden"
              Expect.isFalse (next.Facts.ContainsKey "vane") "not told of"
              Expect.equal (Invariants.check Evolve.empty next) [] "invariants"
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
          } ]
