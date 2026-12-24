/// The journey pages' set (#348, docs/design/travel.md section 13, marks P1 to P5): a few made-up maps on the sample
/// openings, and what each journey must meet. Code finds the seeds that bring it about, so the pages are the ones play
/// would write. The sets for wording the note have `tune` in their names; the others are read once, by readers who have not seen the note.
module RPGGen.Eval.JourneySet

open System
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type private Place = { Name: string; Is: string }

/// Start --near miles-- Near (not visited); Start --miles-- Middle --far miles-- Goal (visited); Middle -- Elsewhere (not
/// visited); Start -- Secret (hidden).
type private Map =
    { Opening: Setup.OpeningSpec
      Before: string
      Near: Place
      Middle: Place
      Goal: Place
      Elsewhere: Place
      Secret: Place }

let private compass =
    { Opening = Samples.compass
      Before =
        "They had walked the coast road twice that week, out to the salt pans and the light beyond them and home again. Now Cliff Foot lay grey behind them, and nothing there was left to do."
      Near =
        { Name = "Wrack Farm"
          Is = "A low farm of tarred boards above the tide line, with nets drying on the pigsty." }
      Middle =
        { Name = "The Salt Pans"
          Is = "Square shallow pools shine to the edge of the sea, with a boiling house smoking among them." }
      Goal =
        { Name = "Gannet Light"
          Is = "A white lighthouse on a rock, joined to the land by a causeway of green stones." }
      Elsewhere =
        { Name = "Tolling Mere"
          Is = "A round lake in the reeds, where a village stands on legs." }
      Secret =
        { Name = "The Smugglers' Stair"
          Is = "A cut stair behind the falls, black with lamp smoke." } }

let private bell =
    { Opening = Samples.drownedBell
      Before =
        "They had been out to the mainland and back, past the toll house to the bishop's vineyard, and had learned only that the road was long. The steps were as wet as they had left them."
      Near =
        { Name = "The Ropewalk"
          Is = "A shed half a mile long on the mud flats, where men walk backwards all day twisting rope." }
      Middle =
        { Name = "Causeway Toll House"
          Is = "A squat brick house where the causeway meets the land, with a striped pole across the road." }
      Goal =
        { Name = "The Bishop's Vineyard"
          Is = "Terraces of old vines on a south slope, and a yellow house with its shutters closed." }
      Elsewhere =
        { Name = "Lantern Fen"
          Is = "Wet meadows cut by ditches, with a lamp on a post at every crossing." }
      Secret =
        { Name = "The Chapel Crypt"
          Is = "A flooded crypt under the chapel, where something large has been dragged." } }

let private greyhollow =
    { Opening = Samples.greyhollow
      Before =
        "Twice they had gone down to the valley for rope and oil, by the shepherds' huts and the bridge town, and twice climbed back. The gate had not moved."
      Near =
        { Name = "Cairn Hill"
          Is = "A bare hill with one great heap of stones on it, and a bench beside the heap." }
      Middle =
        { Name = "The Shepherds' Huts"
          Is = "Six turf huts in the lee of a crag, with dogs on the roofs." }
      Goal =
        { Name = "Bridge Town"
          Is = "A town built along both sides of one long bridge, with the river loud under every floor." }
      Elsewhere =
        { Name = "The Copper Terraces"
          Is = "Old mine terraces stained green, with a few chimneys still smoking." }
      Secret =
        { Name = "The Queen's Postern"
          Is = "A small door in the cliff that only the old queens used." } }

let private compassInland =
    { Opening = Samples.compass
      Before =
        "Twice they had taken the inland road, over the ford to the salt merchants' town, and twice come back with sand still in their boots. Cliff Foot had nothing new to show them."
      Near =
        { Name = "Kelp Yard"
          Is = "A stone yard where seaweed is burned in long pits, with racks of it drying on every wall." }
      Middle =
        { Name = "Marl Ford"
          Is = "A wide shallow ford marked with white posts, and a hut for the man who keeps them." }
      Goal =
        { Name = "Saltmarket"
          Is = "A small walled town with one gate, white streets and gulls on every roof." }
      Elsewhere =
        { Name = "Heron Weir"
          Is = "A weir of woven willow across a slow river, with a house built on top of it." }
      Secret =
        { Name = "The Wreckers' Cellar"
          Is = "A cellar under the dunes, stacked with other people's cargo." } }

let private bellDyke =
    { Opening = Samples.drownedBell
      Before =
        "They knew the north dyke by now, with its pump house and the brick kilns at the end of it. It had brought them back to the steps with dust on their coats."
      Near =
        { Name = "The Glass Yard"
          Is = "Three furnaces under one long roof, with broken glass heaped by colour outside." }
      Middle =
        { Name = "The Pump House"
          Is = "A tall brick house on the dyke, with a beam that rises and falls through its wall." }
      Goal =
        { Name = "Kiln End"
          Is = "Rows of brick kilns like beehives, and the brickmakers' cottages in between." }
      Elsewhere =
        { Name = "Osier Island"
          Is = "A low island of willow beds, reached by a plank road." }
      Secret =
        { Name = "The Drowned Vault"
          Is = "A vault below the water line, where the Doge's old seals are kept." } }

let private greyhollowPass =
    { Opening = Samples.greyhollow
      Before =
        "The way over the shoulder of the mountain was no longer strange to them: they had gone by the hermit's chapel to the mining town and come back. The gate stood as it had stood."
      Near =
        { Name = "Goat Fold"
          Is = "A round stone fold on a shelf of grass, with a hut built into its wall." }
      Middle =
        { Name = "The Hermit's Chapel"
          Is = "A chapel no bigger than a cart, with a bell hung in the tree beside it." }
      Goal =
        { Name = "Tin Street"
          Is = "A mining town of one steep street, with a stream running down the middle of it." }
      Elsewhere =
        { Name = "The Larch House"
          Is = "A tall wooden inn alone among larches, painted red." }
      Secret =
        { Name = "The Bricked Gallery"
          Is = "An old mine gallery, bricked up from the inside." } }

let private lone =
    { Opening = Samples.lone
      Before = "The road to the mill and the market beyond it was well known by now, and it had led back here."
      Near =
        { Name = "Beggar's Orchard"
          Is = "Apple trees gone wild inside a broken wall." }
      Middle =
        { Name = "Three Wheel Mill"
          Is = "A mill with three wheels in a row, one of them turning." }
      Goal =
        { Name = "Oxgate Market"
          Is = "A wide muddy square with pens on every side." }
      Elsewhere =
        { Name = "Hob's Quarry"
          Is = "A deep quarry with a pond at the bottom." }
      Secret =
        { Name = "The Hollow Oak"
          Is = "A hollow tree with a ladder down inside it." } }

type private Toward =
    | Near
    | Goal

/// `Miles`: of the way to Near, or of the two ways to Goal. `Want`: what the journey must meet.
type private Case =
    { Id: string
      Map: Map
      Toward: Toward
      Miles: int * int
      Terrain: Terrain
      Want: string }

let private case id map toward miles terrain want =
    { Id = id
      Map = map
      Toward = toward
      Miles = miles
      Terrain = terrain
      Want = want }

let private blindCases =
    [ case "c1" compass Goal (8, 6) Terrain.Open "quiet"
      case "c2" compass Near (5, 5) Terrain.Open "quiet"
      case "c3" compass Goal (9, 28) Terrain.Open "night"
      case "c4" compass Goal (8, 6) Terrain.Rough "threat"
      case "c5" compass Goal (8, 6) Terrain.Open "traveller"
      case "c6" compass Goal (8, 6) Terrain.Open "need"
      case "c7" compass Near (9, 9) Terrain.Rough "sight"
      case "c8" compass Goal (7, 8) Terrain.Open "news"
      case "b1" bell Near (4, 4) Terrain.Open "quiet"
      case "b2" bell Goal (6, 7) Terrain.Open "quiet"
      case "b3" bell Goal (5, 6) Terrain.Rough "quiet"
      case "b4" bell Goal (6, 7) Terrain.Open "threat"
      case "b5" bell Near (8, 8) Terrain.Open "threat"
      case "b6" bell Goal (6, 7) Terrain.Open "traveller"
      case "b7" bell Goal (6, 7) Terrain.Open "find"
      case "b8" bell Goal (9, 7) Terrain.Open "news"
      case "g1" greyhollow Goal (10, 26) Terrain.Rough "night"
      case "g2" greyhollow Near (3, 3) Terrain.Rough "quiet"
      case "g3" greyhollow Goal (7, 5) Terrain.Rough "threat"
      case "g4" greyhollow Goal (7, 5) Terrain.Rough "traveller"
      case "g5" greyhollow Goal (7, 5) Terrain.Rough "need"
      case "g6" greyhollow Goal (7, 5) Terrain.Open "sight"
      case "g7" greyhollow Goal (7, 5) Terrain.Rough "find"
      case "g8" greyhollow Goal (7, 5) Terrain.Rough "weather" ]

/// The second set, after the first was spent: other places, other rows of the road table, eight nights.
let private secondCases =
    [ case "d1" compassInland Goal (7, 7) Terrain.Open "quiet"
      case "d2" compassInland Near (4, 4) Terrain.Open "quiet"
      case "d3" compassInland Goal (10, 25) Terrain.Open "night"
      case "d4" compassInland Goal (12, 13) Terrain.Rough "night"
      case "d5" compassInland Goal (8, 6) Terrain.Rough "threat"
      case "d6" compassInland Goal (7, 7) Terrain.Open "traveller"
      case "d7" compassInland Goal (7, 7) Terrain.Open "need"
      case "d8" compassInland Near (8, 8) Terrain.Rough "sight"
      case "d9" compassInland Goal (8, 7) Terrain.Open "news"
      case "e1" bellDyke Near (5, 5) Terrain.Open "quiet"
      case "e2" bellDyke Goal (6, 6) Terrain.Rough "quiet"
      case "e3" bellDyke Goal (11, 22) Terrain.Open "night"
      case "e4" bellDyke Goal (7, 6) Terrain.Open "threat"
      case "e5" bellDyke Near (8, 8) Terrain.Open "threat"
      case "e6" bellDyke Goal (7, 6) Terrain.Open "traveller"
      case "e7" bellDyke Goal (7, 6) Terrain.Open "find"
      case "e8" bellDyke Goal (8, 8) Terrain.Open "news"
      case "h1" greyhollowPass Goal (12, 24) Terrain.Rough "night"
      case "h2" greyhollowPass Goal (6, 6) Terrain.Rough "threat"
      case "h3" greyhollowPass Goal (6, 6) Terrain.Rough "traveller"
      case "h4" greyhollowPass Goal (6, 6) Terrain.Rough "need"
      case "h5" greyhollowPass Goal (6, 6) Terrain.Open "sight"
      case "h6" greyhollowPass Goal (6, 6) Terrain.Rough "find"
      case "h7" greyhollowPass Goal (6, 6) Terrain.Rough "weather" ]

let private tuningCases =
    [ case "t1" lone Goal (8, 6) Terrain.Open "quiet"
      case "t2" lone Goal (9, 27) Terrain.Open "night"
      case "t3" lone Near (6, 6) Terrain.Rough "threat"
      case "t4" lone Goal (8, 6) Terrain.Open "traveller"
      case "t5" lone Goal (8, 6) Terrain.Open "need"
      case "t6" lone Goal (8, 6) Terrain.Rough "sight"
      case "t7" lone Goal (8, 6) Terrain.Open "find"
      case "t8" lone Goal (8, 6) Terrain.Open "news"
      case "t9" lone Goal (8, 6) Terrain.Open "weather" ]

let private id (place: Place) = LocationId(Slug.ofName place.Name)

let private pagesOf (case: Case) : Page list =
    let map = case.Map
    let opening = Setup.opening map.Opening |> Result.defaultWith (fun errors -> failwith $"%A{errors}")
    let world = Evolve.fold Evolve.empty opening
    let start = world.PartyLocation

    let place (place: Place) =
        LocationCreated
            { Id = id place
              Name = place.Name
              Description = place.Is
              Visual = place.Is
              Exits = []
              Tags = Set.empty }

    let road tags one (oneName: string) other (otherName: string) miles =
        let exit toward name =
            ExitAdded(
                (if toward = one then other else one),
                { To = toward
                  Label = $"the road to {name}"
                  Tags = tags }
            )

        [ exit other otherName
          exit one oneName
          WayMeasured
              { One = one
                Other = other
                Miles = miles
                Terrain = case.Terrain } ]

    let open' = Set.empty
    let startName = world.Locations[start].Name
    let first, second = case.Miles

    let blank number narration events : Page =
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
          Events = events
          Beat = narration
          Summary = narration
          Narration = narration
          Shot = None
          ImagePrompt = None
          Image = None
          Audio = None
          Timings = Map.empty }

    let went toward = PartyMoved(toward, world.Party)

    [ blank
          0
          map.Opening.StartDescription
          (opening
           @ [ for one in [ map.Near; map.Middle; map.Goal; map.Elsewhere; map.Secret ] -> place one ]
           @ road open' start startName (id map.Near) map.Near.Name first
           @ road open' start startName (id map.Middle) map.Middle.Name first
           @ road open' (id map.Middle) map.Middle.Name (id map.Goal) map.Goal.Name second
           @ road open' (id map.Middle) map.Middle.Name (id map.Elsewhere) map.Elsewhere.Name 7
           @ road (Set.singleton "hidden") start startName (id map.Secret) map.Secret.Name 3)
      blank 1 map.Before [ went (id map.Middle); went (id map.Goal); went (id map.Middle); went start ] ]

let private toward (case: Case) =
    match case.Toward with
    | Near -> case.Map.Near
    | Goal -> case.Map.Goal

let private stopOf (events: Event list) =
    events
    |> List.tryPick (function
        | RoadStopped stop -> Some stop
        | _ -> None)

/// What a journey met, in the set's words, and the row of the road table.
let private met (events: Event list) =
    match stopOf events with
    | None when events |> List.exists _.IsLongRestEnded -> "night", None
    | None -> "quiet", None
    | Some stop ->
        (match stop.Kind with
         | RoadKind.Traveller -> "traveller"
         | RoadKind.News(Some _) -> "news"
         | RoadKind.News None -> "news of nowhere"
         | RoadKind.Need -> "need"
         | RoadKind.Sight -> "sight"
         | RoadKind.Find -> "find"
         | RoadKind.Weather -> "weather"
         | RoadKind.Threat -> "threat"),
        stop.Row

let private header (case: Case) seed : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = case.Id
      Title = case.Map.Opening.Bible.Title
      Created = DateTimeOffset.UnixEpoch
      Seed = seed
      Parent = None
      Style = None
      Difficulty = Some StoryDifficulty.Normal
      Follows = None }

/// A page to write: its case, its seed, and what the reader of it must know.
type Item =
    {
        Id: string
        Header: StoryHeader
        Pages: Page list
        Turn: Shared.PlayerTurn
        Want: string
        /// The row of the road table that it tells.
        Told: string option
        /// What code decided, in its own words.
        Beat: string
        Ends: string
        /// The names that must not be on the page: the hidden place, and the roadside's, which is ours.
        Never: string list
    }

let private itemOf (case: Case) (seed: uint64) =
    let pages = pagesOf case
    let goal = toward case

    let turn: Shared.PlayerTurn =
        { Shared.PlayerTurn.first $"We go to {goal.Name}." with
            Toward = Some(id goal) }

    let journey =
        match Pipeline.journeyOf pages turn with
        | Ok(Some journey) -> journey
        | other -> failwith $"{case.Id} is no journey: %A{other}"

    let header = header case seed
    let page, _ = JourneyStep.draft header pages turn.Input journey
    let after = Evolve.ofPages (pages @ [ page ])
    let found = met page.Events

    found,
    { Id = $"{case.Id}-{seed}"
      Header = header
      Pages = pages
      Turn = turn
      Want = case.Want
      Told = snd found
      Beat = page.Beat
      Ends =
        (match stopOf page.Events with
         | Some _ -> $"on the road, not yet at {goal.Name}"
         | None -> goal.Name)
      Never =
        [ case.Map.Secret.Name
          if (stopOf page.Events).IsSome then
              after.Locations[after.PartyLocation].Name ] }

/// The set's pages, always the same: for each case the first seeds that bring about what it wants, no row of the road
/// table twice.
let private picked (cases: Case list) (seeds: int) (told: Set<string>) =
    cases
    |> List.collect (List.replicate seeds)
    |> List.mapFold
        (fun (used: Set<string>, next: Map<string, uint64>) case ->
            let from = next.TryFind case.Id |> Option.defaultValue 1UL

            let seed, row, item =
                Seq.initInfinite (fun step -> from + uint64 step)
                |> Seq.truncate 20000
                |> Seq.tryPick (fun seed ->
                    let (kind, row), item = itemOf case seed

                    if kind = case.Want && row |> Option.forall (used.Contains >> not) then
                        Some(seed, row, item)
                    else
                        None)
                |> Option.defaultWith (fun () -> failwith $"{case.Id}: no seed gives {case.Want}")

            item, (Set.union used (Set.ofList (Option.toList row)), next.Add(case.Id, seed + 1UL)))
        (told, Map.empty)
    |> fun (items, (told, _)) -> items, told

/// The pages of a set; none tells what another set tells. `pages` was read on 24 December and is spent: the first page
/// of each of its cases is `pages-tune-2`. `pages-2` is the one to be read next.
let items (set: string) : Item list =
    let tuning, told = picked tuningCases 1 Set.empty
    let spent, told = picked blindCases 2 told

    match set with
    | "pages-2" -> picked secondCases 2 told |> fst
    | "pages" -> spent
    | "pages-tune-2" -> spent |> List.chunkBySize 2 |> List.map List.head
    | _ -> tuning

type Outcome =
    {
        Id: string
        Want: string
        Beat: string
        Ends: string
        Narration: string
        Failed: string option
        /// Names on the page that the players do not know, found by code (a part of P4).
        Named: string list
        Seconds: float
    }

let write (engine: Shared.Engine) (_: int) (item: Item) =
    task {
        let! turned = Pipeline.turnOrAsk engine item.Header item.Pages item.Turn ignore CancellationToken.None

        let narration, failed, seconds =
            match turned with
            | Ok(Shared.Written page) -> page.Narration, None, page.Timings["total"]
            | Ok(Shared.DmAsks(question, _)) -> "", Some $"asked: {question}", 0.0
            | Error error -> "", Some error, 0.0

        return
            { Id = item.Id
              Want = item.Want
              Beat = item.Beat
              Ends = item.Ends
              Narration = narration
              Failed = failed
              Named =
                item.Never |> List.filter (fun name -> narration.Contains(name, StringComparison.OrdinalIgnoreCase))
              Seconds = seconds }
    }

/// The pages for a blind reader, by number: what code decided, then the page. Not what was wanted of it.
let sheet (outcomes: Outcome list) =
    outcomes
    |> List.mapi (fun index outcome ->
        $"## Page {index + 1}\n\nDecided: {outcome.Beat}\n\nThe page must end: {outcome.Ends}\n\nThe page:\n\n{outcome.Narration}\n")
    |> String.concat "\n"
