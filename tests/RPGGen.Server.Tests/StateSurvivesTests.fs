/// What a reader does with a book, over the state that pages have made (docs/design/state-survives.md): companions who wait,
/// prisoners, a promise half paid, a till, shut ways, another land, a weapon taken up, spent pools and rests. Any run of pages,
/// tear-outs, forks and next books leaves what the pages that are left tell, on disk and in every view.
module RPGGen.Server.Tests.StateSurvivesTests

open System
open System.IO
open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server
open RPGGen.Tests

type private Act =
    | Walk of way: int
    /// A bandit comes to the page, beaten: not on the opening, so that a lost page can have made him.
    | Meet
    | Recruit
    | TellToWait
    | CallAlong
    | Tie
    | LeaveTied
    | Free
    | Owe
    | PayHalf
    | KeepShop
    | Buy
    | TakeUp
    | Shut
    | OpenUp
    | Tire
    | Rest
    | FindLand
    | SendHome
    | JudgePart
    /// A secret with its one clue in the cave.
    | Hide

type private Step =
    | Turn of Act
    | TearOut
    | ForkAt of page: int
    | NextBook

let private acts =
    [ Meet
      Recruit
      TellToWait
      CallAlong
      Tie
      LeaveTied
      Free
      Owe
      PayHalf
      KeepShop
      Buy
      TakeUp
      Shut
      OpenUp
      Tire
      Rest
      FindLand
      SendHome
      JudgePart
      Hide ]

let private genAct = Gen.frequency [ 2, Gen.choose (0, 4) |> Gen.map Walk; 5, Gen.elements acts ]

let private genStep =
    Gen.frequency
        [ 10, Gen.map Turn genAct
          3, Gen.constant TearOut
          1, Gen.choose (0, 20) |> Gen.map ForkAt
          1, Gen.constant NextBook ]

type private StepsArb =
    static member Acts() = genAct |> Gen.listOf |> Arb.fromGen
    static member Steps() = genStep |> Gen.listOf |> Arb.fromGen

let private config =
    { FsCheckConfig.defaultConfig with
        arbitrary = [ typeof<StepsArb> ]
        endSize = 40
        maxTest = 40 }

let private tam = CharacterId "old-tam"
let private rook = CharacterId "rook"
let private gate = LocationId "far-gate"
let private foot = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"

let private ctx: Decide.Context =
    { Rng = Rng.fixedRolls [ 4 ]
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

/// What the rules make of an answer; nothing of what they refuse.
let private answered world ops =
    let _, events, _ = Decide.applyOps ctx world ops
    events

let private hero name : Setup.PcSpec =
    { Name = name
      Pronouns = Some Pronouns.She
      Concept = "a fighter"
      Visual = $"{name}, tall and grey"
      Description = "steady"
      Class = "fighter"
      Abilities =
        { Str = 16
          Dex = 12
          Con = 14
          Int = 10
          Wis = 11
          Cha = 10 }
      Skills = [ Athletics; Perception ]
      Expertise = []
      Gear =
        [ { Name = "Longsword"
            Kind = Weapon "longsword"
            Count = 1
            Equip = true } ]
      GoldGp = 20 }

let private somebody name statBlock : Op =
    CreateCharacter
        { Name = name
          Pronouns = Some Pronouns.He
          Concept = "a man of the shore"
          Visual = "a weathered man"
          Description = "a weathered man"
          StatBlock = statBlock
          Attitude = Indifferent
          Place = Place "here"
          Carrying = [] }

let private placeNamed name : Op =
    CreateLocation
        { Name = name
          Description = "a quiet place"
          Visual = "grey stone"
          ConnectTo = Some(Place "here")
          WayThere = $"the way to {name}"
          WayBack = "the way back"
          PartyEntersNow = false }

let private arc: Arc =
    { Throughline = ""
      Ending = ""
      Opening =
        { Place = CastKey "k1"
          Situation = ""
          Present = [] }
      Acts = []
      Beats = []
      Cast = []
      Closed = None
      Truth = None }

let private opening: Lazy<Page> =
    lazy
        let begun =
            Setup.opening
                { Bible = Fixture.story.World.Bible
                  StartName = "Cliff Foot"
                  StartDescription = "a beach"
                  StartVisual = "grey shingle"
                  Party = [ hero "Mira"; hero "Bram" ]
                  Weather = "cold rain"
                  StartMinutes = 9 * 60
                  Brief = None
                  Given = []
                  Land = None
                  Nearby = [] }
            |> fun begun -> Expect.wantOk begun "the opening is valid"

        let world = Evolve.fold Evolve.empty begun

        let made = answered world [ placeNamed "Ledge Cave"; placeNamed "Old Mill"; somebody "Old Tam" None ]

        let home = Evolve.fold world made

        let region =
            RegionOpened
                { Name = "The Shore"
                  Places = home.Locations.Keys |> Set.ofSeq
                  World = None
                  Weather = Some "cold rain" }

        { Blank.page 0 with
            Events = begun @ made @ [ region; ArcDrafted arc ]
            Narration = "Old Tam stands by the Ledge Cave and the Old Mill." }

/// The page that this act makes after `pages`, by the functions that play uses.
let private written (pages: Page list) (act: Act) : Page =
    let world = Evolve.ofPages pages
    let page = Blank.page pages.Length

    let said input =
        { page with
            Input = input
            Events = Escorted.waiting pages world input [] }

    let told events =
        { page with
            Events = events @ [ TimeAdvanced 90 ] }

    let plotted events =
        { page with
            Plotted = Some world.Notebook
            Arced = Some events }

    let promise = world.Promises |> List.tryLast |> Option.filter _.Open
    let isHere who = world.Characters.TryFind who |> Option.exists (fun person -> person.Location = world.PartyLocation)

    match act with
    | Walk way ->
        match
            world.Locations[world.PartyLocation].Exits
            |> List.filter (fun exit -> not (exit.Tags.Contains "locked"))
        with
        | [] -> page
        | ways -> told (Escorted.moves [] world ways[way % ways.Length].To)
    | Meet when not (world.Characters.ContainsKey rook) ->
        told (answered world [ somebody "Rook" (Some "bandit") ] @ [ FoesPaid [ rook ] ])
    | Recruit -> told (answered world [ JoinParty(tam, "fighter") ])
    | TellToWait -> said "Old Tam, wait here."
    | CallAlong -> said "Old Tam, come along with us."
    | Tie when isHere rook -> told [ BoundSet(rook, true) ]
    | LeaveTied when world.Bound.ContainsKey rook && isHere rook -> told [ WaitSet(rook, Some world.PartyLocation) ]
    | Free when world.Bound.ContainsKey rook && isHere rook -> told [ BoundSet(rook, false); WaitSet(rook, None) ]
    | Owe when promise.IsNone ->
        told
            [ PromiseMade
                  { Id = Promises.nextId world tam
                    From = tam
                    Amount = 10
                    Item = None
                    For = "the ferry"
                    Made = world.Clock
                    Open = true } ]
    | PayHalf ->
        promise
        |> Option.map (fun owed -> told [ PromisePaid(owed.Id, 5); GoldChanged(world.Party.Head, 5) ])
        |> Option.defaultValue page
    | KeepShop when not (world.Shops.ContainsKey tam) ->
        plotted
            [ ShopSet(
                  tam,
                  { Stock = Map [ "rope", 3 ]
                    Goods = []
                    Till = 12
                    Mood = TradeMood.Plain
                    Haggled = None }
              ) ]
    | Buy ->
        world.Shops.TryFind tam
        |> Option.map (fun shop ->
            { page with
                Counter =
                    Some
                        [ { Trader = tam
                            Line = Some "bought a rope"
                            Roll = None
                            TakesBack = false
                            Events =
                              [ GoldChanged(world.Party.Head, -1); ShopSet(tam, { shop with Till = shop.Till + 1 }) ] } ] })
        |> Option.defaultValue page
    | TakeUp ->
        world.Items.Values
        |> Seq.tryFind (fun item -> item.Kind.IsWeapon && item.Holder = HeldBy world.Party.Head)
        |> Option.map (fun item -> told [ TookUp(world.Party.Head, OwnThing.Thing item.Id) ])
        |> Option.defaultValue page
    | Shut when world.Shut.IsEmpty ->
        told
            [ WayShut
                  { One = LocationId "cliff-foot"
                    Other = LocationId "ledge-cave"
                    Seen = "A gate bars the way."
                    Open = "The gate stands open."
                    Until = Opener.Held(ItemId "a-key") } ]
    | OpenUp when not world.Shut.IsEmpty ->
        told [ WayOpened(LocationId "cliff-foot", LocationId "ledge-cave", "The gate stands open.") ]
    | Tire ->
        let hero = world.Characters[world.Party.Head]
        told [ for KeyValue(name, _) in hero.Resources -> ResourceSet(hero.Id, name, 0) ]
    | Rest -> told [ TimeAdvanced(8 * 60); LongRestEnded(GameTime(World.minutes world.Clock + 8 * 60)) ]
    | FindLand when not (world.Locations.ContainsKey gate) ->
        let way toward : Exit =
            { To = toward
              Label = "the far road"
              Tags = Set.empty }

        plotted
            [ LocationCreated
                  { Id = gate
                    Name = "Far Gate"
                    Description = "a gate in a wall"
                    Visual = "a tall gate"
                    Exits = [ way world.PartyLocation ]
                    Tags = Set.empty }
              ExitAdded(world.PartyLocation, way gate)
              RegionOpened
                  { Name = "The Far Land"
                    Places = Set.singleton gate
                    World = None
                    Weather = Some "snow" } ]
    | SendHome -> told (answered world [ LeaveParty(tam, Friendly); MoveCharacter(tam, Place "ledge-cave") ])
    | JudgePart -> plotted [ PartJudged(cave, foot, true) ]
    | Hide ->
        { page with
            Plotted =
                Some
                    { world.Notebook with
                        Secrets =
                            [ { Truth = "The cave runs through to the sea."
                                Clues =
                                  [ { Text = "The cave smells of salt."
                                      Site = AtPlace cave
                                      FoundOn = None } ]
                                EarnedOn = None
                                ToldOn = None } ] } }
    | _ -> page

let private header id : StoryHeader =
    { Fixture.story.Header with
        Id = id
        Title = id }

/// Stored as play stores it: the page, then the plot step's line, then the deals.
let private write stories id (page: Page) =
    let isDone what result = Expect.isOk result $"page {page.Number}'s {what}"

    Store.append
        stories
        id
        { page with
            Plotted = None
            Arced = None
            Counter = None }
    |> isDone "text"

    page.Plotted
    |> Option.iter (fun notebook ->
        Store.appendPlot stories id page.Number notebook (page.Arced |> Option.defaultValue [])
        |> isDone "plot")

    page.Counter
    |> Option.defaultValue []
    |> List.iter (Store.appendCounter stories id page.Number >> isDone "deal")

let private load stories id = Expect.wantOk (Store.load stories id) "loads"

/// Everything that the reader and the DM are shown, and what must hold of any world.
let private shownOf (isWhole: bool) (story: Store.Story) =
    let world = story.World

    // Where a page is lost that took them there, a companion joins somewhere else than the party stands, until it moves (#599).
    let isKnown (fault: string) = not isWhole && fault.EndsWith "is not with the party"
    Expect.equal (Invariants.check world world |> List.filter (isKnown >> not)) [] "invariants"
    Expect.equal (List.distinct world.Party) world.Party "nobody is in the party twice"
    let people = Bestiary.people (fun _ -> None) story.Pages

    for person in people do
        let id = CharacterId person.Id

        if world.Characters[id].Life = Alive then
            Expect.equal (person.Fate = "bound") (world.Bound.ContainsKey id) $"{person.Name} on the people page"

            if World.isAway world world.Characters[id] then
                Expect.equal person.Fate "waiting" $"{person.Name} waits, on the people page"

    StoryView.ofStory story, people, Slice.stateSlice world story.Pages, Slice.resolversState false world story.Pages

let private shown = shownOf true

/// The book after these pages, as if they had closed it, at a wayside inn: its page 0.
let private nextBook (pages: Page list) : Page list =
    let last = List.last pages

    let closing =
        { last with
            Arced = Some((last.Arced |> Option.defaultValue []) @ [ BookClosed last.Number ]) }

    let before = Evolve.ofPages pages

    let sequel =
        Expect.wantOk (Sequel.ofBook "The Shore" (List.truncate last.Number pages @ [ closing ])) "a next book"

    let sequel = Sequel.startingAt (Sequel.wayside sequel) sequel
    let next = Evolve.fold Evolve.empty sequel.Setup
    Expect.equal next sequel.World "page 0's events make the world"

    let owed (world: World) =
        Promises.opened world |> List.map (fun promise -> promise.From, promise.Amount, promise.For)

    Expect.equal (owed next) (owed before) "what is owed is owed still, no more and no less"
    Expect.equal (Map.count next.Shops) (Map.count before.Shops) "the shops"
    Expect.isEmpty next.Shut "no way stays shut"

    let companions (world: World) = world.Characters.Values |> Seq.filter _.Joined.IsSome |> Seq.map _.Id |> Seq.toList

    Expect.equal (companions next) (companions before) "the companions"

    Expect.equal
        (companions next |> List.filter (fun id -> World.isAway next next.Characters[id]))
        (companions before |> List.filter (fun id -> World.isAway before before.Characters[id]))
        "those who wait"

    [ { Blank.page 0 with
          Events = sequel.Setup @ [ ArcDrafted arc ]
          Narration = "A week had gone by." } ]

/// Each kind of state, from the page before the one that makes it to the pages after.
let private stories: (string * Act list) list =
    [ "a prisoner led along, left and found gone", [ Meet; Tie; Walk 0; LeaveTied; Walk 0; Rest; Walk 0; Walk 0 ]
      "a prisoner freed", [ Meet; Tie; Tire; Free; Walk 0 ]
      "a companion who waits, and is fetched", [ Recruit; TellToWait; Walk 0; Rest; Walk 0; Walk 0 ]
      "a companion who is called", [ Recruit; TellToWait; Walk 0; CallAlong; Walk 0 ]
      "a promise half paid", [ Owe; PayHalf; Rest; PayHalf; Walk 0 ]
      "a till", [ KeepShop; Buy; Walk 0; Rest; Buy ]
      "a shut way", [ Shut; Walk 0; Walk 0; OpenUp; Walk 0 ]
      "a weapon taken up", [ TakeUp; Walk 0; Rest ]
      "a power spent and a rest", [ Tire; Rest; Tire ]
      "a companion who left and went home", [ Recruit; SendHome; Walk 0; Walk 0; Recruit; Walk 0 ]
      "a part of a place", [ JudgePart; Walk 0; Walk 0 ]
      "another land and back", [ Recruit; Meet; Tie; FindLand; TellToWait; Walk 2; Rest; Walk 0; Walk 0 ] ]

/// These pages, and one for each act.
let private played (pages: Page list) (acts: Act list) =
    acts |> List.fold (fun pages act -> pages @ [ written pages act ]) pages

[<Tests>]
let secretTests =
    test "a secret of the old land waits while the party is in another, on whichever page the book is" {
        let pages = played [ opening.Value ] [ Hide; FindLand; Walk 2; Rest; Walk 0 ]
        let isParked count = (World.parked (Evolve.ofPages (List.truncate count pages))).Count = 1

        Expect.equal
            [ for count in 2 .. pages.Length -> isParked count ]
            [ false; false; true; true; false ]
            "torn back to any page it is as that page left it"
    }

[<Tests>]
let tests =
    testList
        "what pages made survives what is done with the book"
        [ for name, acts in stories do
              test $"{name}: torn out page by page, told another way from each, and gone on from in a next book" {
                  use folder = new Fixture.Stories()
                  let stories = folder.Root
                  let pages = played [ opening.Value ] acts
                  Expect.isOk (Store.create stories (header "book")) "created"
                  pages |> List.iter (write stories "book")

                  for length in pages.Length .. -1 .. 1 do
                      let left = List.truncate length pages
                      let story = load stories "book"
                      Expect.equal (story.Pages, story.World) (left, Evolve.ofPages left) "the pages that are left"
                      let view = shown story

                      let fork =
                          Expect.wantOk (Store.fork stories "book" (length - 1) 9UL DateTimeOffset.UnixEpoch) "a fork"

                      let telling = load stories fork.Id
                      Expect.equal (telling.Pages, telling.World) (story.Pages, story.World) "the fork is the same"
                      let _, people, state, asked = view
                      let _, people', state', asked' = shown telling
                      Expect.equal (people', state', asked') (people, state, asked) "and shows the same"

                      // The next book, back over the long road, about the old land, and the book after that.
                      let next = played (nextBook left) [ Walk 0; Walk 0; Walk 0; Rest; Walk 1 ]

                      for count in 1 .. next.Length do
                          let pages = List.truncate count next
                          shown { story with Pages = pages } |> ignore

                      nextBook next |> ignore

                      if length > 1 then
                          Expect.isOk (Store.tearOut stories "book") "torn out"
              }

              test $"{name}: with any page lost, it opens and goes on" {
                  let pages = played [ opening.Value ] acts

                  for lost in 1 .. pages.Length - 1 do
                      let isLost (page: Page) = page.Number = lost

                      let left =
                          pages
                          |> List.map (fun page -> if isLost page then Blank.page lost else page)
                          |> LostPages.fill isLost

                      for more in 0..4 do
                          let pages = played left (List.truncate more [ Walk 0; Walk 0; Rest; Walk 0 ])
                          shownOf false { Fixture.story with Pages = pages } |> ignore
              }

          testPropertyWithConfig
              config
              "any run of pages, tear-outs, forks and next books: the story on disk is the pages that are left"
              (fun (steps: Step list) ->
                  use folder = new Fixture.Stories()
                  let stories = folder.Root

                  let begin' (at: string) pages =
                      let id = $"book-{at}"
                      Expect.isOk (Store.create stories (header id)) "created"
                      pages |> List.iter (write stories id)
                      id, pages

                  let step (id: string, pages: Page list) (at: int, step: Step) =
                      let id, pages =
                          match step with
                          | Turn act ->
                              let page = written (load stories id).Pages act
                              write stories id page
                              id, pages @ [ page ]
                          | TearOut when pages.Length = 1 -> id, pages
                          | TearOut ->
                              Expect.isOk (Store.tearOut stories id) "torn out"
                              id, List.truncate (pages.Length - 1) pages
                          | ForkAt page ->
                              let page = page % pages.Length

                              let fork =
                                  Expect.wantOk (Store.fork stories id page (uint64 at) DateTimeOffset.UtcNow) "forked"

                              fork.Id, List.truncate (page + 1) pages
                          | NextBook -> begin' (string at) (nextBook pages)

                      let story = load stories id
                      Expect.equal story.Pages pages "the pages that are left"
                      Expect.equal story.World (Evolve.ofPages pages) "and the world they tell"
                      shown story |> ignore
                      id, pages

                  steps |> List.indexed |> List.fold step (begin' "first" [ opening.Value ]) |> ignore)

          testPropertyWithConfig
              config
              "with any one line damaged the story opens, every view of it is there, and the next page can be written"
              (fun (acts: Act list, line: NonNegativeInt, next: Act list) ->
                  use folder = new Fixture.Stories()
                  let stories = folder.Root
                  let id = "harmed"
                  Expect.isOk (Store.create stories (header id)) "created"
                  write stories id opening.Value

                  for act in acts do
                      written (load stories id).Pages act |> write stories id

                  let path (name: string) = Path.Combine(Store.folder stories id, name)

                  let lines =
                      [ for name in [ "pages.jsonl"; "notebook.jsonl"; "counter.jsonl" ] do
                            if File.Exists(path name) then
                                for index in 0 .. (File.ReadAllLines(path name)).Length - 1 do
                                    if (name, index) <> ("pages.jsonl", 0) then
                                        name, index ]

                  if not lines.IsEmpty then
                      let name, index = lines[line.Get % lines.Length]

                      File.ReadAllLines(path name)
                      |> Array.mapi (fun at text -> if at = index then text.Substring(0, text.Length / 2) else text)
                      |> fun lines -> File.WriteAllLines(path name, lines)

                      shownOf false (load stories id) |> ignore

                      for act in Walk 0 :: Walk 1 :: next do
                          written (load stories id).Pages act |> write stories id

                      shownOf false (load stories id) |> ignore) ]
