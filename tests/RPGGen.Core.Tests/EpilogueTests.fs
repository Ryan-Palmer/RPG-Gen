/// The epilogue (#581, docs/design/epilogue.md): who is worth telling of, what is said of them, and what the log gets.
module RPGGen.Core.Tests.EpilogueTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private tam = CharacterId "old-tam"
let private far = LocationId "far-mill"

let private blank number : Page =
    { Number = number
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

let private someone name place : Character =
    { world.Characters[tam] with
        Id = CharacterId(Slug.ofName name)
        Name = name
        Life = Alive
        Attitude = Indifferent
        Location = place
        Equipped = Set.empty }

let private mill =
    LocationCreated
        { world.Locations[world.PartyLocation] with
            Id = far
            Name = "Far Mill"
            Exits = [] }

/// A closed book of three pages: `events` happen on page 1, and `summaries` are those of pages 1 and 2.
let private book (events: Event list) (summaries: string * string) =
    let first, second = summaries

    [ { blank 0 with Events = setupEvents }
      { blank 1 with
          Events = mill :: events
          Summary = first
          Narration = first }
      { blank 2 with
          Summary = second
          Narration = second
          Arced = Some [ ArcDrafted arc; BookClosed 2 ] } ]

let private due pages = Expect.wantSome (Epilogue.due pages) "an epilogue"
let private names (epilogue: Epilogue.Epilogue) = epilogue.People |> List.map _.Who.Name

let private promise who kept =
    let made: Promise =
        { Id = PromiseId $"p-{who}"
          From = CharacterId who
          Amount = 20
          Item = None
          For = "finding the ferry"
          Made = GameTime 0
          Open = true }

    PromiseMade made :: (if kept then [ PromiseKept made.Id ] else [])

let private netta = someone "Netta Quill" world.PartyLocation
let private bram = someone "Bram Osk" far
let private isolde = someone "Isolde Wren" world.PartyLocation
let private corin = someone "Corin Vale" world.PartyLocation

[<Tests>]
let tests =
    testList
        "epilogue"
        [ test "only a closed book whose people the players know has one, and only once" {
              let named = "Netta Quill sold them a map.", "Netta Quill waved them off."
              let pages = book [ CharacterCreated netta ] named
              Expect.equal (names (due pages)) [ "Netta Quill" ] "alive, and on two pages"

              let still =
                  List.truncate 2 pages
                  @ [ { pages[2] with
                          Arced = Some [ ArcDrafted arc ] } ]

              Expect.isNone (Epilogue.due still) "the book is open"

              let once = book [ CharacterCreated netta ] ("Netta Quill sold them a map.", "They went on.")
              Expect.isNone (Epilogue.due once) "one page is a passing meeting"

              let told =
                  pages
                  @ [ { blank 3 with
                          Events = Epilogue.events (Evolve.ofPages pages) (due pages) } ]

              Expect.isNone (Epilogue.due told) "it is told"
              Expect.isTrue (Epilogue.isTold told) "and is the epilogue"
              Expect.equal (Epilogue.without told) pages "the book without it"
          }

          test "no foe, no hero, nobody without a name of their own, and nobody whom no page named" {
              let foe =
                  { netta with
                      Name = "Netta Quill"
                      Attitude = Hostile }

              let guard = someone "Guard" world.PartyLocation

              let pages =
                  book
                      [ CharacterCreated foe
                        CharacterCreated guard
                        CharacterCreated bram
                        yield! promise "bram-osk" false ]
                      ("The Guard and Netta Quill met Mira.", "The Guard, Netta Quill and Mira parted.")

              Expect.isNone (Epilogue.due pages) "nobody"
          }

          test "a fact from the log goes before being alive, and at most three are told of, one of them dead" {
              let pages =
                  book
                      [ for person in [ netta; bram; isolde; corin ] do
                            CharacterCreated person
                        yield! promise "bram-osk" true
                        LifeChanged(isolde.Id, Dead)
                        LifeChanged(corin.Id, Dead)
                        AttitudeChanged(netta.Id, Friendly) ]
                      ("Netta Quill, Bram Osk, Isolde Wren and Corin Vale met.",
                       "Netta Quill and Bram Osk buried Isolde Wren.")

              let epilogue = due pages
              Expect.equal (names epilogue) [ "Bram Osk"; "Netta Quill"; "Isolde Wren" ] "the living first"

              Expect.equal
                  (epilogue.People |> List.map _.Fact)
                  [ "Bram Osk promised the party a reward and paid it, for this: finding the ferry."
                    "Netta Quill was no friend of the party at first, and became one."
                    "Isolde Wren is dead: they died in the story." ]
                  "one fact each"

              Expect.equal (epilogue.People |> List.map _.Pages.Length) [ 2; 2; 2 ] "and the pages that name them"
          }

          test "nobody living, no epilogue" {
              let pages =
                  book
                      [ CharacterCreated netta; LifeChanged(netta.Id, Dead) ]
                      ("Netta Quill fell.", "They buried Netta Quill.")

              Expect.isNone (Epilogue.due pages) "the dead do not speak"
          }

          test "a reward still owed is told as that" {
              let pages =
                  book
                      [ CharacterCreated netta; yield! promise "netta-quill" false ]
                      ("Netta Quill asked.", "They left.")

              Expect.stringContains
                  (due pages).People.Head.Fact
                  "promised the party 20 gold, and it was still owed"
                  "owed"
          }

          test "they meet at the first one's safe home, else at the last safe place, and the others send word" {
              let both = "Netta Quill and Bram Osk met.", "Netta Quill and Bram Osk parted."
              let people = [ CharacterCreated bram; CharacterCreated netta; yield! promise "bram-osk" true ]

              let unsafe = due (book people both)
              Expect.equal unsafe.Place far "no safe place: where the first one is"
              Expect.equal (unsafe.People |> List.map _.Part) [ Epilogue.Comes; Epilogue.SendsWord ] "one is there"

              let safeHere = due (book (PlaceJudged(world.PartyLocation, true) :: people) both)
              Expect.equal safeHere.Place world.PartyLocation "where the party was"
              Expect.equal (safeHere.People |> List.map _.Part) [ Epilogue.Comes; Epilogue.Comes ] "Bram Osk comes"

              let home =
                  due (
                      book
                          (PlaceJudged(far, true) :: people
                           @ [ PartyMoved(far, world.Party); PartyMoved(world.PartyLocation, world.Party) ])
                          both
                  )

              Expect.equal home.Place far "his own home"
          }

          test "the log gets four months, the way there and who is there; what had an end is over" {
              let hero = world.Party.Head

              let pages =
                  book
                      [ CharacterCreated bram
                        yield! promise "bram-osk" true
                        PlaceJudged(world.PartyLocation, true)
                        ConditionAdded(hero, Poisoned, Some(GameTime 10_000)) ]
                      ("Bram Osk came.", "Bram Osk left.")

              let before = Evolve.ofPages pages
              let epilogue = due pages
              let after = Evolve.fold before (Epilogue.events before epilogue)
              let days clock = World.minutes clock / (24 * 60)
              Expect.equal (days after.Clock - days before.Clock) 120 "months"
              Expect.equal (World.minutes after.Clock % (24 * 60)) (17 * 60) "in the early evening"
              Expect.equal after.PartyLocation epilogue.Place "the party is there"
              Expect.equal after.Characters[bram.Id].Location epilogue.Place "and so is he"
              Expect.isFalse (after.Characters[hero].Conditions.ContainsKey Poisoned) "the poison is long gone"
              Expect.isEmpty (Invariants.check before after) "invariants"
          }

          test "the next book begins from the last page, not from the epilogue" {
              let pages =
                  book [ CharacterCreated netta ] ("Netta Quill sold them a map.", "Netta Quill waved them off.")

              let told =
                  pages
                  @ [ { blank 3 with
                          Events = Epilogue.events (Evolve.ofPages pages) (due pages)
                          Summary = "Some months later they met." } ]

              Expect.equal (Sequel.ofBook "Mill Ford" told) (Sequel.ofBook "Mill Ford" pages) "the same next book"
          } ]
