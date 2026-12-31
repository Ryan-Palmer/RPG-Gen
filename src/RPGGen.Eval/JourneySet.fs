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

let private compassNorth =
    { Opening = Samples.compass
      Before =
        "They had been up the north track and back, by the signal hill to the boat builders' cove, and knew every bend of it. Cliff Foot looked smaller each time they came home to it."
      Near =
        { Name = "The Net Lofts"
          Is = "Tall black sheds on stilts, with nets hung from every beam." }
      Middle =
        { Name = "Signal Hill"
          Is = "A round green hill with a basket of firewood on a pole at the top." }
      Goal =
        { Name = "Keel Cove"
          Is = "A deep cove full of half-built boats, with planks steaming over long fires." }
      Elsewhere =
        { Name = "Oyster Bank"
          Is = "A bank of white shells by a slow creek, with three huts on it." }
      Secret =
        { Name = "The Lamp Room"
          Is = "A sealed room in the cliff where the old lamps are still kept." } }

let private bellFerry =
    { Opening = Samples.drownedBell
      Before =
        "They had gone up the west embankment twice, past the eel market to the paper mills, and come back both times by the same stones. Saint Orla's Steps were as crowded and as sly as ever."
      Near =
        { Name = "The Dye Works"
          Is = "Long sheds over a ditch that runs red one day and blue the next." }
      Middle =
        { Name = "The Eel Market"
          Is = "A paved square with stone troughs, all of them moving." }
      Goal =
        { Name = "Rag Mills"
          Is = "Three water mills in a row, with sheets of paper drying in every loft." }
      Elsewhere =
        { Name = "Poplar Bank"
          Is = "A straight bank planted with poplars, and a tea house at the end of it." }
      Secret =
        { Name = "The Ledger House"
          Is = "A shuttered house where the Doge's true accounts are hidden." } }

let private greyhollowEast =
    { Opening = Samples.greyhollow
      Before =
        "They knew the east road now, by the charcoal clearing to the walled orchard town, and had come back up it for the second time. The gate was just as they had left it."
      Near =
        { Name = "The Falling Barn"
          Is = "A great barn propped up with tree trunks on its downhill side." }
      Middle =
        { Name = "The Charcoal Clearing"
          Is = "A black clearing with four smoking mounds, and a hut made of bark." }
      Goal =
        { Name = "Quince Walls"
          Is = "A small town inside a high round wall, with fruit trees trained up both sides of it." }
      Elsewhere =
        { Name = "Slate Water"
          Is = "A long dark lake with a road of flat stones along its shore." }
      Secret =
        { Name = "The Second Gate"
          Is = "A gate like the first, buried to its lintel in scree." } }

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

let private compassWest =
    { Opening = Samples.compass
      Before =
        "Twice they had taken the west road, by the lime kilns to the abbey fields, and twice come home with chalk on their boots. Cliff Foot had not missed them."
      Near =
        { Name = "Shearers' Green"
          Is = "A wide common cropped short by sheep, with a pump in the middle." }
      Middle =
        { Name = "The Lime Kilns"
          Is = "Two squat kilns in a white cutting, breathing smoke." }
      Goal =
        { Name = "Abbey Fields"
          Is = "A ruined abbey with cabbages planted in rows down its nave." }
      Elsewhere =
        { Name = "Heron Weir"
          Is = "A long weir over brown water, with a heron on every post." }
      Secret =
        { Name = "The Tide Door"
          Is = "A door in the sea wall that opens only at the lowest tide." } }

let private bellSouth =
    { Opening = Samples.drownedBell
      Before =
        "They had been south along the dyke and home again, by the glass sheds to the salt barges, and could have walked it blind. Saint Orla's Steps were just as they had left them."
      Near =
        { Name = "Cooper's Yard"
          Is = "A yard stacked with barrels to the height of a house." }
      Middle =
        { Name = "The Glass Sheds"
          Is = "A row of brick sheds with a furnace glowing in each." }
      Goal =
        { Name = "Barge Haven"
          Is = "A still basin crowded with flat barges, and washing strung between the masts." }
      Elsewhere =
        { Name = "Willow Sluice"
          Is = "A stone sluice under old willows, with a keeper's hut on top." }
      Secret =
        { Name = "The Drowned Stair"
          Is = "A stair that goes down into the canal and does not stop." } }

let private greyhollowSouth =
    { Opening = Samples.greyhollow
      Before =
        "They had been down the south road and back, by the ram pens to the slate town, and their knees remembered every mile. The gate stood as it had stood."
      Near =
        { Name = "Cobbler's Rest"
          Is = "A stone shelter with a row of old boots nailed over its door." }
      Middle =
        { Name = "The Ram Pens"
          Is = "A maze of dry stone pens on a windy shoulder of the hill." }
      Goal =
        { Name = "Tilerstown"
          Is = "A steep town where every wall and every roof is slate." }
      Elsewhere =
        { Name = "Crow Ladder"
          Is = "A cliff path cut in steps, with an iron chain to hold." }
      Secret =
        { Name = "The Queen's Well"
          Is = "A dry shaft behind the gate, with a rope that is still new." } }

let private loneNorth =
    { Opening = Samples.lone
      Before =
        "The road by the hop fields to the bell foundry was an old friend by now, and it had brought its walker back again."
      Near =
        { Name = "Goose Common"
          Is = "A flat common with a pond, and more geese than grass." }
      Middle =
        { Name = "The Hop Fields"
          Is = "Tall green rows of hops on poles, with an oast house at the end." }
      Goal =
        { Name = "Foundry Bridge"
          Is = "A bridge with a bell foundry built on its middle arch." }
      Elsewhere =
        { Name = "Candle Row"
          Is = "A street of chandlers' shops, white with old wax." }
      Secret =
        { Name = "The Bell Pit"
          Is = "A pit in the wood where a cracked bell was buried." } }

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

/// The third set, for pages that code and the Narrator tell between them: other places; the rows of the road table that
/// the tuning pages do not tell; eight nights, and two stops on a second day.
let private thirdCases =
    [ case "k1" compassNorth Goal (6, 8) Terrain.Open "quiet"
      case "k2" compassNorth Near (5, 5) Terrain.Open "quiet"
      case "k3" compassNorth Goal (12, 21) Terrain.Open "night"
      case "k4" compassNorth Goal (11, 14) Terrain.Rough "night"
      case "k5" compassNorth Goal (7, 7) Terrain.Rough "threat"
      case "k6" compassNorth Goal (6, 8) Terrain.Open "traveller"
      case "k7" compassNorth Goal (23, 23) Terrain.Open "need"
      case "k8" compassNorth Near (9, 9) Terrain.Rough "sight"
      case "k9" compassNorth Goal (6, 8) Terrain.Open "news"
      case "m1" bellFerry Near (4, 4) Terrain.Open "quiet"
      case "m2" bellFerry Goal (7, 5) Terrain.Rough "quiet"
      case "m3" bellFerry Goal (9, 26) Terrain.Open "night"
      case "m4" bellFerry Goal (6, 8) Terrain.Open "threat"
      case "m5" bellFerry Near (9, 9) Terrain.Open "threat"
      case "m6" bellFerry Goal (6, 8) Terrain.Open "traveller"
      case "m7" bellFerry Goal (6, 8) Terrain.Open "find"
      case "m8" bellFerry Goal (6, 8) Terrain.Open "news"
      case "n1" greyhollowEast Goal (13, 23) Terrain.Rough "night"
      case "n2" greyhollowEast Goal (5, 7) Terrain.Rough "threat"
      case "n3" greyhollowEast Goal (5, 7) Terrain.Rough "traveller"
      case "n4" greyhollowEast Goal (5, 7) Terrain.Rough "need"
      case "n5" greyhollowEast Goal (5, 7) Terrain.Open "sight"
      case "n6" greyhollowEast Goal (5, 7) Terrain.Rough "find"
      case "n7" greyhollowEast Goal (5, 7) Terrain.Rough "weather" ]

/// The fourth set, for the pages that the Narrator tells: quiet walks of one day and changes of weather, at other places.
let private fourthCases =
    [ case "p1" compassWest Near (4, 4) Terrain.Open "quiet"
      case "p2" compassWest Goal (6, 8) Terrain.Open "quiet"
      case "p3" compassWest Goal (5, 6) Terrain.Rough "quiet"
      case "p4" compassWest Goal (6, 8) Terrain.Open "weather"
      case "q1" bellSouth Near (6, 6) Terrain.Open "quiet"
      case "q2" bellSouth Goal (7, 5) Terrain.Open "quiet"
      case "q3" bellSouth Near (3, 3) Terrain.Rough "quiet"
      case "q4" bellSouth Goal (7, 7) Terrain.Open "weather"
      case "r1" greyhollowSouth Near (5, 5) Terrain.Rough "quiet"
      case "r2" greyhollowSouth Goal (8, 6) Terrain.Open "quiet"
      case "r3" greyhollowSouth Goal (5, 7) Terrain.Rough "weather"
      case "r4" greyhollowSouth Near (9, 9) Terrain.Open "weather"
      case "s1" loneNorth Near (7, 7) Terrain.Open "quiet"
      case "s2" loneNorth Goal (4, 6) Terrain.Rough "quiet"
      case "s3" loneNorth Goal (8, 6) Terrain.Open "weather"
      case "s4" loneNorth Near (9, 9) Terrain.Rough "weather" ]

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

/// More tuning pages for the join: stops on a second or third day.
let private tuningNights =
    [ case "u1" lone Goal (60, 23) Terrain.Open "traveller"
      case "u2" lone Goal (24, 23) Terrain.Open "news"
      case "u3" lone Goal (48, 23) Terrain.Open "sight"
      case "u4" lone Goal (60, 23) Terrain.Open "threat"
      case "u5" lone Goal (24, 30) Terrain.Open "night" ]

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
        /// Code's words, when it tells the page; "" when the Narrator does.
        Words: string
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
    let page, note = JourneyStep.draft header pages turn.Input journey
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
      // Empty: the Narrator tells it, also under a first sentence of code's (#483).
      Words = (if note.IsSome then "" else page.Narration)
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

/// The pages of a set. `pages` was read on 24 December and is spent: the first page of each of its cases is
/// `pages-tune-2`. `pages-3` is spent too, and tells nothing that a tuning page tells; `pages-4` is the one to be read next;
/// `pages-tune-3` is `pages-tune-2` with more nights. (`pages-2`, spent
/// too, is in the history: commit f2aa7bd8.)
let items (set: string) : Item list =
    let tuning, told = picked tuningCases 1 Set.empty
    let spent = picked blindCases 2 told |> fst
    let tuningAgain = spent |> List.chunkBySize 2 |> List.map List.head

    let third () =
        let told = told + (tuningAgain |> List.collect (_.Told >> Option.toList) |> Set.ofList)
        picked thirdCases 2 told

    match set with
    | "pages-4" -> picked fourthCases 1 Set.empty |> fst
    | "pages-3" -> third () |> fst
    | "pages-tune-3" -> tuningAgain @ (picked tuningNights 1 (third () |> snd) |> fst)
    | "pages" -> spent
    | "pages-tune-2" -> tuningAgain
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

let private outcomeOf (item: Item) (narration: string) failed seconds =
    { Id = item.Id
      Want = item.Want
      Beat = item.Beat
      Ends = item.Ends
      Narration = narration
      Failed = failed
      Named = item.Never |> List.filter (fun name -> narration.Contains(name, StringComparison.OrdinalIgnoreCase))
      Seconds = seconds }

/// The pages of a set that code tells: no model.
let byCode (set: string) =
    items set
    |> List.filter (fun item -> item.Words <> "")
    |> List.map (fun item -> outcomeOf item item.Words None 0.0)

/// The pages of a set that the Narrator tells.
let byNarrator (set: string) = items set |> List.filter (fun item -> item.Words = "")

let write (engine: Shared.Engine) (_: int) (item: Item) =
    task {
        let! turned = Pipeline.turnOrAsk engine item.Header item.Pages item.Turn ignore CancellationToken.None

        return
            match turned with
            | Ok(Shared.Written page) -> outcomeOf item page.Narration None page.Timings["total"]
            | Ok(Shared.DmAsks(question, _)) -> outcomeOf item "" (Some $"asked: {question}") 0.0
            | Ok(Shared.AsksDm put) -> outcomeOf item "" (Some $"for the DM: {put.Question}") 0.0
            | Error error -> outcomeOf item "" (Some error) 0.0
    }

/// The pages for a blind reader, by number: what code decided, then the page. Not what was wanted of it.
let sheet (outcomes: Outcome list) =
    outcomes
    |> List.mapi (fun index outcome ->
        $"## Page {index + 1}\n\nDecided: {outcome.Beat}\n\nThe page must end: {outcome.Ends}\n\nThe page:\n\n{outcome.Narration}\n")
    |> String.concat "\n"
