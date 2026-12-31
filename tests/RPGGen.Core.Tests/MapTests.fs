/// The book's map (#340, docs/design/map.md): where places stand, what is uncovered, and where the party may set out for.
module RPGGen.Core.Tests.MapTests

open Expecto
open RPGGen.Core
open RPGGen.Core.PlayersView

let private place number = LocationId $"place-{number}"

/// A made-up country: each place joined to one before it, and some to another as well. Names are 6 to 34 letters long.
let private country seed count =
    let rng = System.Random(seed: int)

    let ways =
        [ for number in 1 .. count - 1 do
              Layout.way (place (rng.Next number)) (place number)

              if number > 2 && rng.Next 4 = 0 then
                  Layout.way (place (rng.Next(number - 1))) (place number) ]
        |> Set.ofList

    Map.ofList [ for number in 0 .. count - 1 -> place number, 6 + rng.Next 29 ], ways

/// The part of a country known when only its first `count` places are.
let private partOf count (letters: Map<LocationId, int>, ways: Set<Layout.Way>) =
    let known = Set.ofList [ for number in 0 .. count - 1 -> place number ]

    letters |> Map.filter (fun id _ -> known.Contains id),
    ways |> Set.filter (fun (one, other) -> known.Contains one && known.Contains other)

let private pairs items =
    items
    |> List.mapi (fun index one -> items |> List.skip (index + 1) |> List.map (fun other -> one, other))
    |> List.concat

let private faults (letters: Map<LocationId, int>) (sheet: Layout.Sheet) =
    let rooms = sheet.Spots |> Map.toList |> List.map (fun (id, spot) -> id, Layout.room letters[id] spot)

    [ for (one, first), (other, second) in pairs rooms do
          if Layout.touch first second then
              $"{one} touches {other}"
      for id, room in rooms do
          if not (Layout.within Layout.frame room) then
              $"{id} is off the sheet"

          if Layout.kept |> List.exists (Layout.touch room) then
              $"{id} lies on the fold or an ornament" ]

let private mira = CharacterId "mira"

let private location id name exits =
    LocationCreated
        { Id = LocationId id
          Name = name
          Description = $"about {name}"
          Visual = ""
          Exits =
            [ for toward, tags in exits ->
                  { To = LocationId toward
                    Label = $"the way to {toward}"
                    Tags = Set.ofList tags } ]
          Tags = Set.empty }

let private page number narration events : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = ""
      Summary = ""
      Narration = narration
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Cast = None
      Setting = None
      Plotted = None
      Arced = None
      Interpreted = None }

/// The party began at the ford and went on to the inn. A way leads on from the inn to the mill, a hidden one to the crypt,
/// and past the mill lie the fort and a farm; the farm has been named.
let private pages =
    [ page
          0
          "Rain at the ford."
          [ StoryBegan(Fixture.bible, LocationId "ford")
            location "ford" "Black Ford" [ "inn", [] ]
            location "inn" "Reed Inn" [ "ford", []; "mill", []; "crypt", [ "hidden" ] ]
            location "mill" "Nettle Mill" [ "inn", []; "fort", []; "farm", [] ]
            location "crypt" "Bone Crypt" [ "inn", [] ]
            location "fort" "Iron Fort" [ "mill", [] ]
            location "farm" "Gull Farm" [ "mill", [] ] ]
      page 1 "The inn is warm. A carter speaks of Gull Farm." [ PartyMoved(LocationId "inn", [ mira ]) ] ]

let private chartOf pages = Chart.ofPages pages (Evolve.ofPages pages)
let private find id (chart: Chart.Chart) = chart.Places |> List.find (fun place -> place.Id = LocationId id)

[<Tests>]
let tests =
    testList
        "Map"
        [ testList
              "the layout"
              [ for seed in 1..12 do
                    test $"made-up country {seed}: 14 places fit one sheet, nothing touches or crosses the fold" {
                        let letters, ways = country seed 14
                        let sheets = Layout.add ignore seed letters ways Map.empty

                        Expect.equal
                            (sheets |> Map.map (fun _ sheet -> sheet.Spots.Count) |> Map.toList)
                            [ 1, 14 ]
                            "one"

                        Expect.equal (faults letters sheets[1]) [] "no faults"
                    }

                    test
                        $"made-up country {seed}: as it grows nothing moves, sheets follow, and the party stands on no name" {
                        let whole = country seed 32

                        let last =
                            [ 1..32 ]
                            |> List.fold
                                (fun (sheets: Layout.Sheets) count ->
                                    let letters, ways = partOf count whole
                                    let grown = Layout.add ignore seed letters ways sheets

                                    for KeyValue(number, sheet) in sheets do
                                        for KeyValue(id, spot) in sheet.Spots do
                                            Expect.equal
                                                grown[number].Spots[id]
                                                spot
                                                "a place keeps its sheet and spot"

                                        for KeyValue(way, bend) in sheet.Bends do
                                            Expect.equal grown[number].Bends[way] bend "a road keeps its bend"

                                    Expect.equal
                                        (grown.Values |> Seq.collect _.Spots.Keys |> Seq.sort |> List.ofSeq)
                                        (List.ofSeq letters.Keys)
                                        "each place is on one sheet"

                                    for sheet in grown.Values do
                                        Expect.isLessThanOrEqual sheet.Spots.Count 14 "a sheet is not crowded"
                                        Expect.equal (faults letters sheet) [] "no faults"

                                        for KeyValue(here, _) in sheet.Spots do
                                            let party = Layout.standing letters sheet here |> Option.get

                                            for KeyValue(id, spot) in sheet.Spots do
                                                if id <> here then
                                                    Expect.isFalse
                                                        (Layout.touch
                                                            (Layout.figures party)
                                                            (Layout.room letters[id] spot))
                                                        $"the party at {here} stands clear of {id}"

                                    grown)
                                Map.empty

                        Expect.isGreaterThan last.Count 1 "32 places need more than one"
                    }

                test "the same country is laid out the same way twice" {
                    let letters, ways = country 3 30

                    Expect.equal
                        (Layout.add ignore 3 letters ways Map.empty)
                        (Layout.add ignore 3 letters ways Map.empty)
                        "same"
                }

                test "a new place goes on the sheet of the place it is joined to while that has room" {
                    let letters = Map.ofList [ for number in 0..2 -> place number, 8 ]

                    let on spots : Layout.Sheet =
                        { Spots = Map.ofList spots
                          Bends = Map.empty }

                    let sheets =
                        Map.ofList
                            [ 1, on [ place 0, { X = 480.0; Y = 540.0 } ]; 2, on [ place 1, { X = 480.0; Y = 540.0 } ] ]

                    let grown = Layout.add ignore 1 letters (Set.ofList [ Layout.way (place 0) (place 2) ]) sheets
                    Expect.isTrue (grown[1].Spots.ContainsKey(place 2)) "beside its neighbour, not on the last sheet"
                } ]

          testList
              "what is uncovered"
              [ test "visited, in sight, heard of, and the rest not told" {
                    let chart = chartOf pages

                    Expect.equal
                        (chart.Places |> List.map (fun place -> Id.location place.Id, place.State) |> Map.ofList)
                        (Map.ofList
                            [ "ford", Chart.Visited
                              "inn", Chart.Visited
                              "mill", Chart.InSight
                              "farm", Chart.HeardOf ])
                        "no word of the crypt or the fort"
                }

                test
                    "a place of the arc's that no page named shows when an open way leads there, and nothing past it (#536)" {
                    let way toward tags =
                        { To = LocationId toward
                          Label = $"the way to {toward}"
                          Tags = Set.ofList tags }

                    let made =
                        [ location "shed" "Tar Shed" [ "inn", []; "loft", [] ]
                          location "loft" "Oil Loft" [ "shed", [] ]
                          location "cellar" "Wine Cellar" [ "inn", [] ]
                          ExitAdded(LocationId "inn", way "shed" [])
                          ExitAdded(LocationId "inn", way "cellar" [ "hidden" ]) ]

                    let sited arced =
                        pages[..0]
                        @ [ { pages[1] with
                                Arced = Some(arced @ made) } ]

                    let chart = chartOf (sited [])
                    let shed = find "shed" chart
                    Expect.equal (shed.State, shed.Description, shed.Ways) (Chart.InSight, "", []) "its name only"
                    Expect.isTrue (shed.Spot.IsSome && shed.MaySetOut) "it stands on the sheet, and they may go"
                    Expect.contains ((find "inn" chart).Ways |> List.map _.To) (LocationId "shed") "by this way"

                    for hidden in [ "loft"; "cellar" ] do
                        Expect.isFalse
                            (chart.Places |> List.exists (fun place -> place.Id = LocationId hidden))
                            $"no {hidden}"

                    Expect.isTrue
                        ((seen (sited []) "" (Evolve.ofPages (sited []))).Unknown.Contains(LocationId "shed"))
                        "every prompt still leaves it out"

                    // People and things that nobody has met: of the arc's cast or a side quest's, or in the world already.
                    let secret name kind =
                        { Key = CastKey "k1"
                          Kind = kind
                          Name = name
                          Role = ""
                          Wants = None
                          Bound = None
                          Safe = false
                          Hub = None
                          Pronouns = None }

                    let arc cast =
                        ArcDrafted
                            { Throughline = ""
                              Ending = ""
                              Opening =
                                { Place = CastKey "k1"
                                  Situation = ""
                                  Present = [] }
                              Acts = []
                              Beats = []
                              Cast = cast
                              Closed = None
                              Truth = None }

                    let side cast =
                        SideQuestDrafted
                            { Key = SideKey "s1"
                              Hook = HookKey "h1"
                              Quest = QuestId "q1"
                              Shape = SideShape.Hunt
                              Stakes = { Who = CastKey "k1"; Loses = "" }
                              HandIn = None
                              Cast = cast
                              Beats = []
                              Drafted = 1
                              Stage = SideRunning }

                    // As the arc makes one: nobody has read of it.
                    let sealed' = CastMade.made 1UL (Evolve.ofPages pages) [ secret "Tar Shed" CastThing ]

                    let shows pages = (chartOf pages).Places |> List.exists (fun place -> place.Id = LocationId "shed")

                    for events, name in
                        [ [ arc [ secret "Tar" CastPerson ] ], "one of the arc's"
                          [ arc [ secret "Tar Shed" CastThing ] ], "a thing of the arc's"
                          [ side [ secret "Tar" CastPerson ] ], "one of a side quest's"
                          sealed', "a thing in the world" ] do
                        Expect.isFalse (shows (sited events)) $"a name that tells of {name} stays hidden"

                    // Drawn once, it stays, whoever is thought of later.
                    let next = page 2 "They rest." []
                    let kept = Chart.drawn (sited [] @ [ next ]) |> Option.toList

                    let later =
                        page 3 "They rest on." []
                        |> fun page ->
                            { page with
                                Arced = Some [ arc [ secret "Tar" CastPerson ] ] }

                    Expect.isTrue (shows (sited [] @ [ { next with Events = kept }; later ])) "no place goes back under"
                }

                test "a place not visited tells its name only" {
                    let chart = chartOf pages

                    for id in [ "mill"; "farm" ] do
                        let place = find id chart
                        Expect.equal (place.Description, place.Ways, place.Pages) ("", [], []) id

                    let inn = find "inn" chart
                    Expect.equal inn.Description "about Reed Inn" "what the party saw"

                    Expect.equal
                        (inn.Ways |> List.map _.To)
                        [ LocationId "ford"; LocationId "mill" ]
                        "not the hidden way"

                    Expect.equal ((find "ford" chart).Pages, inn.Pages) ([ 0; 1 ], [ 1 ]) "pages"
                }

                test "a road shows once the party has stood at one end" {
                    let chart = chartOf pages

                    Expect.equal
                        (chart.Roads |> List.map fst |> Set.ofList)
                        (Set.ofList
                            [ Layout.way (LocationId "ford") (LocationId "inn")
                              Layout.way (LocationId "inn") (LocationId "mill") ])
                        "nothing past the mill"
                }

                test "what a page uncovers is stored with it, and the rest never moves" {
                    let keep (pages: Page list) =
                        let last: Page = List.last pages

                        List.truncate (pages.Length - 1) pages
                        @ [ { last with
                                Events = last.Events @ Option.toList (Chart.drawn pages) } ]

                    let first = keep (List.truncate 1 pages)
                    let second = keep (first @ [ pages[1] ])
                    Expect.isNone (Chart.drawn (second @ [ page 2 "They rest." [] ])) "nothing new to store"

                    let spots (chart: Chart.Chart) =
                        chart.Places |> List.choose (fun place -> place.Spot |> Option.map (fun spot -> place.Id, spot))

                    let before, after = spots (chartOf first), spots (chartOf second) |> Map.ofList

                    for id, spot in before do
                        Expect.equal after[id] spot "it stands where it stood"

                    let third =
                        keep (second @ [ page 2 "The wheel turns." [ PartyMoved(LocationId "mill", [ mira ]) ] ])

                    let laid = spots (chartOf third) |> Map.ofList

                    for KeyValue(id, spot) in after do
                        Expect.equal laid[id] spot "and still does"

                    Expect.isTrue (laid.ContainsKey(LocationId "fort")) "the fort is in sight from the mill"
                }

                test "an old story's sheet, laid out when it was opened, is kept with its next page" {
                    let spots (chart: Chart.Chart) =
                        chart.Places |> List.map (fun place -> place.Id, place.Spot) |> Map.ofList

                    let opened = spots (chartOf pages)
                    let next = page 2 "The wheel turns." [ PartyMoved(LocationId "mill", [ mira ]) ]
                    let event = Chart.drawn (pages @ [ next ]) |> Option.get

                    let played =
                        spots (
                            chartOf (
                                pages
                                @ [ { next with
                                        Events = next.Events @ [ event ] } ]
                            )
                        )

                    for KeyValue(id, spot) in opened do
                        Expect.equal played[id] spot "nothing moves"
                } ]

          testList
              "stories that are not whole"
              [ let spots pages =
                    (chartOf pages).Places
                    |> List.choose (fun place -> place.Spot |> Option.map (fun spot -> place.Id, spot))
                    |> Map.ofList

                // An old story with no map in its log: from page 1 each page finds a way to one more place.
                let old =
                    pages
                    @ [ for number in 2..9 do
                            page
                                number
                                "On they went."
                                [ location $"hut-{number}" $"Hut {number}" []
                                  ExitAdded(
                                      LocationId(if number % 3 = 0 then "ford" else "inn"),
                                      { To = LocationId $"hut-{number}"
                                        Label = "a path"
                                        Tags = Set.empty }
                                  ) ] ]

                test "an old story keeps its map when pages are torn out or it is forked, stored or not" {
                    let whole = spots old
                    let last = List.last old

                    let stored =
                        List.truncate (old.Length - 1) old
                        @ [ { last with
                                Events = last.Events @ Option.toList (Chart.drawn old) } ]

                    Expect.equal (spots stored) whole "storing it moves nothing"

                    for count in 1 .. old.Length - 1 do
                        for KeyValue(id, spot) in spots (List.truncate count stored) do
                            Expect.equal whole[id] spot $"{id} after {count} pages"
                }

                test "a story read once for all its pages is read as those pages alone would be" {
                    // The arc makes a place on page 2, and page 5 is the first to name it.
                    let story =
                        old
                        |> List.map (fun held ->
                            match held.Number with
                            | 2 ->
                                { held with
                                    Arced = Some [ location "vault" "Silent Vault" [] ] }
                            | 5 ->
                                { held with
                                    Narration = "They hear of the Silent Vault." }
                            | _ -> held)

                    let along = PlayersView.seenOnMapAlong story

                    let unknownAt =
                        [ for count in 1 .. story.Length do
                              let before = List.truncate count story
                              let world = Evolve.ofPages before
                              let once, alone = along count world, PlayersView.seenOnMap before world
                              Expect.equal once alone $"after {count} pages"
                              once.Unknown.Contains(LocationId "vault") ]

                    Expect.contains unknownAt true "nobody knows of the vault before it is named"
                    Expect.isFalse (List.last unknownAt) "and everybody after"
                }

                test "a stop on the road is no place of the map, though the party stands there (#348)" {
                    let spot = LocationId "spot"

                    let made =
                        match location "spot" "Roadside" [ "inn", []; "mill", [] ] with
                        | LocationCreated place ->
                            LocationCreated
                                { place with
                                    Tags = Set.singleton World.roadside }
                        | other -> other

                    let toSpot =
                        ExitAdded(
                            LocationId "inn",
                            { To = spot
                              Label = "the spot on the road"
                              Tags = Set.empty }
                        )

                    let chart = chartOf (pages @ [ page 2 "A cart." [ made; toSpot; PartyMoved(spot, [ mira ]) ] ])
                    Expect.isFalse (chart.Places |> List.exists (fun place -> place.Id = spot)) "no place"
                    Expect.isNone chart.Party "nor on a sheet"

                    Expect.isFalse ((find "inn" chart).Ways |> List.exists (fun way -> way.To = spot)) "nor on a slip"

                    Expect.equal (find "mill" chart).State Chart.InSight "the road's end is"
                }

                test "a slip says how far a journey is, once a page has named the place (#469)" {
                    let measured one other miles =
                        WayMeasured
                            { One = LocationId one
                              Other = LocationId other
                              Miles = miles
                              Terrain = Terrain.Open }

                    let far id pages = (find id (chartOf pages)).FarOff

                    let road =
                        pages
                        @ [ page
                                2
                                "Rain."
                                [ measured "inn" "mill" 6; measured "mill" "farm" 6; measured "ford" "inn" 2 ] ]

                    Expect.equal (far "mill" road) (Some "a few hours on foot") "no page has named it, but they may go"
                    let stop id pages = (find id (chartOf pages)).MayBeStopped
                    Expect.isTrue (stop "mill" road) "and a stop may come"
                    Expect.isFalse (stop "ford" road) "not on a short walk"
                    Expect.isNone (far "farm" road) "named, but no way they know leads there"
                    Expect.isNone (far "ford" road) "two miles are a walk and no journey"
                    Expect.isNone (far "inn" road) "they are there"

                    let named = road @ [ page 3 "The carter comes from Nettle Mill." [] ]
                    Expect.equal (far "mill" named) (Some "a few hours on foot") "named"

                    let back = named @ [ page 4 "The ford again." [ PartyMoved(LocationId "ford", [ mira ]) ] ]
                    Expect.equal (far "mill" back) (Some "a few hours on foot") "from where they are, by the inn"
                    Expect.isFalse (find "mill" (chartOf back)).MaySetOut "though the button waits at the inn"
                    Expect.isFalse (stop "mill" back) "so no word on the road"

                    let quiet =
                        named
                        @ [ page
                                4
                                "A cart, and back to the inn."
                                [ RoadStopped
                                      { Kind = RoadKind.Weather
                                        Place = LocationId "inn"
                                        From = LocationId "inn"
                                        Next = LocationId "mill"
                                        Goal = LocationId "mill"
                                        Row = None
                                        At = GameTime 0 } ] ]

                    Expect.isTrue (stop "mill" quiet) "the same just after a stop, when none can come: it tells nothing"

                    let unmeasured = pages @ [ page 2 "The carter comes from Nettle Mill." [] ]
                    Expect.isNone (far "mill" unmeasured) "nobody has measured the way"
                }

                test "how long a march is, in words (#469)" {
                    [ 40, "about an hour"
                      80, "about an hour"
                      90, "a few hours"
                      320, "a few hours"
                      321, "most of a day"
                      480, "most of a day"
                      481, "two days"
                      1440, "three days"
                      1760, "four days"
                      2401, "6 days" ]
                    |> List.iter (fun (minutes, words) ->
                        Expect.equal (Road.onFoot minutes) $"{words} on foot" $"{minutes} minutes")
                }

                test "each region has sheets of its own, and the slip says how far the other one is (#365)" {
                    let quest id title =
                        QuestStarted
                            { Id = QuestId id
                              Title = title
                              Goal = "find out"
                              Notes = []
                              Status = Active }

                    let opened name places =
                        RegionOpened
                            { Name = name
                              Places = places |> List.map LocationId |> Set.ofList
                              World = None
                              Weather = None }

                    let first =
                        match pages with
                        | [ opening; inn ] ->
                            [ { opening with
                                  Events =
                                      opening.Events
                                      @ [ opened "the Low Country" [ "ford"; "inn"; "mill"; "crypt"; "fort"; "farm" ] ] }
                              { inn with
                                  Events = inn.Events @ [ quest "son" "The missing son" ] } ]
                        | _ -> failwith "two pages"

                    let road =
                        ExitAdded(
                            LocationId "inn",
                            { To = LocationId "moor"
                              Label = "the long road"
                              Tags = Set.empty }
                        )

                    let miles =
                        WayMeasured
                            { One = LocationId "inn"
                              Other = LocationId "moor"
                              Miles = 60
                              Terrain = Terrain.Open }

                    // The road is made before the region it leads to, as code may do.
                    let ready =
                        first
                        @ [ page
                                2
                                "The act ends."
                                [ location "moor" "Harrowmoor" [ "inn", []; "tor", [] ]
                                  location "tor" "Bell Tor" [ "moor", [] ]
                                  road
                                  miles
                                  opened "the High Moors" [ "moor"; "tor" ] ] ]

                    let sheetOf id chart = (find id chart).Spot |> Option.map fst
                    let before = chartOf ready
                    Expect.equal before.Regions (Map [ 1, "the Low Country"; 2, "the High Moors" ]) "a sheet each"
                    Expect.equal (sheetOf "inn" before, sheetOf "moor" before) (Some 1, Some 2) "no place on two"
                    Expect.equal before.Leaving [ LocationId "inn", "the High Moors" ] "the road out"

                    Expect.equal
                        (find "moor" before).FarOff
                        (Some "three days on foot")
                        "how far, though no page has named it"

                    Expect.isTrue (find "moor" before).MayBeStopped "and that something may happen"

                    Expect.isNone (find "mill" before).FarOff "a way that nobody has measured is short"
                    Expect.isTrue (find "moor" before).MaySetOut "they may go"

                    let there = ready @ [ page 3 "Snow." [ PartyMoved(LocationId "moor", [ mira ]) ] ]
                    let after = chartOf there
                    Expect.equal (find "inn" after).FarOff (Some "three days on foot") "as far back"
                    Expect.isTrue (find "inn" after).MaySetOut "the way back is open"
                    Expect.equal (Option.map fst after.Party) (Some 2) "on the new map"

                    let spot = LocationId "spot"

                    let made =
                        match location "spot" "Roadside" [ "inn", []; "moor", [] ] with
                        | LocationCreated place ->
                            LocationCreated
                                { place with
                                    Tags = Set.singleton World.roadside }
                        | other -> other

                    let stopped =
                        page
                            3
                            "A cart."
                            [ made
                              RoadStopped
                                  { Kind = RoadKind.Weather
                                    Place = spot
                                    From = LocationId "inn"
                                    Next = LocationId "moor"
                                    Goal = LocationId "moor"
                                    Row = None
                                    At = GameTime 0 }
                              PartyMoved(spot, [ mira ]) ]

                    let onTheWay = chartOf (ready @ [ stopped ])

                    Expect.equal
                        (Option.map fst onTheWay.Party)
                        (Some 1)
                        "stopped between the two: still on the old map"

                    let hut =
                        [ location "hut" "Peat Hut" [ "moor", [] ]
                          ExitAdded(
                              LocationId "moor",
                              { To = LocationId "hut"
                                Label = "a track"
                                Tags = Set.empty }
                          ) ]

                    let later = chartOf (there @ [ page 4 "A hut." hut ])
                    Expect.equal (sheetOf "hut" later) (Some 2) "a place made later is in the region it is joined to"
                    Expect.equal (find "ford" later).Spot (find "ford" before).Spot "nothing moves"
                }

                test "a region of 14 places made at once: one sheet, and nothing told of what is still hidden (#365)" {
                    let id number = $"moor-{number}"

                    let ways number =
                        [ if number > 0 then
                              id ((number - 1) / 2), []
                          for next in [ 2 * number + 1; 2 * number + 2 ] do
                              if next < 14 then
                                  id next, [] ]

                    let places = [ for number in 0..13 -> LocationId(id number) ]

                    let region name places =
                        RegionOpened
                            { Name = name
                              Places = Set.ofList places
                              World = None
                              Weather = None }

                    let road =
                        ExitAdded(
                            LocationId "inn",
                            { To = LocationId(id 0)
                              Label = "the long road"
                              Tags = Set.empty }
                        )

                    // Code may lay out the whole map before anybody has seen it.
                    let letters = Map.ofList [ for place in places -> place, 12 ]

                    let joined =
                        Set.ofList
                            [ for number in 1..13 ->
                                  Layout.way (LocationId(id number)) (LocationId(id ((number - 1) / 2))) ]

                    let laid = Layout.add ignore 5 letters joined Map.empty
                    Expect.equal laid.Count 1 "14 places have room on one sheet"

                    let spots = [ for KeyValue(place, spot) in laid[1].Spots -> place, 2, spot ]

                    let made known =
                        [ for number in 0..13 -> location (id number) $"Moor Place {number}" (ways number) ]
                        @ [ if known then
                                road ]
                        @ [ region "The High Moors" places; MapDrawn(spots, []) ]

                    let first =
                        pages
                        |> List.map (fun page ->
                            if page.Number = 0 then
                                { page with
                                    Events =
                                        page.Events
                                        @ [ region
                                                "The Low Country"
                                                (List.map LocationId [ "ford"; "inn"; "mill"; "crypt"; "fort"; "farm" ]) ] }
                            else
                                page)

                    // As in play: each page is kept with what it adds to the map.
                    let first =
                        ([], first)
                        ||> List.fold (fun before page ->
                            let drawn = Chart.drawn (before @ [ page ]) |> Option.toList

                            before
                            @ [ { page with
                                    Events = page.Events @ drawn } ])

                    let hidden = chartOf (first @ [ page 2 "The act ends." (made false) ])
                    Expect.equal hidden.Regions (Map [ 1, "The Low Country" ]) "no name of a region nobody knows"

                    Expect.isFalse
                        (hidden.Places |> List.exists (fun place -> List.contains place.Id places))
                        "nor of its places"

                    let there =
                        first
                        @ [ page 2 "The act ends." (made true)
                            page 3 "Snow." [ PartyMoved(LocationId(id 0), [ mira ]) ] ]

                    let chart = chartOf there
                    Expect.equal chart.Regions (Map [ 1, "The Low Country"; 2, "The High Moors" ]) "both"

                    let known =
                        chart.Places
                        |> List.filter (fun place -> List.contains place.Id places)
                        |> List.map (fun place -> place.Id, Option.map fst place.Spot)

                    Expect.equal
                        (Set.ofList known)
                        (Set.ofList [ for number in 0..2 -> LocationId(id number), Some 2 ])
                        "the first place and the two next to it"

                    Expect.equal
                        ((find (id 0) chart).Spot |> Option.map snd)
                        (Some laid[1].Spots[LocationId(id 0)])
                        "where it was laid out"

                    // A stop on the crossing is not there yet, and they may turn back.
                    let stop =
                        match location "stop" "Roadside" [ "inn", []; id 0, [] ] with
                        | LocationCreated place ->
                            LocationCreated
                                { place with
                                    Tags = Set.singleton World.roadside }
                        | other -> other

                    let halted =
                        first
                        @ [ page 2 "The act ends." (made true)
                            page 3 "A cart." [ stop; PartyMoved(LocationId "stop", [ mira ]) ] ]

                    Expect.isTrue (find "inn" (chartOf halted)).MaySetOut "back"
                    Expect.isTrue (find (id 0) (chartOf halted)).MaySetOut "or on"

                    let back = halted @ [ page 4 "Back." [ PartyMoved(LocationId "inn", [ mira ]) ] ]
                    Expect.isTrue (find (id 0) (chartOf back)).MaySetOut "and later out again"
                }

                test "a place gone past is in sight, by its road, and tells nothing of itself (#348)" {
                    let ride = [ RoadTaken([ LocationId "mill" ], 60); PartyMoved(LocationId "fort", [ mira ]) ]
                    let chart = chartOf (pages @ [ page 2 "The cart rattles on." ride ])
                    let mill = find "mill" chart
                    Expect.equal (mill.State, mill.Description, mill.Ways) (Chart.InSight, "", []) "seen from the road"
                    Expect.equal (find "fort" chart).State Chart.Visited "the end is visited"
                    let road = Layout.way (LocationId "mill") (LocationId "fort")
                    Expect.isTrue (chart.Roads |> List.exists (fun (way, _) -> way = road)) "the road they took"
                }

                test "a place that is missing from the world does not stop the map" {
                    let gone = LocationId "gone"

                    let broken =
                        pages
                        @ [ page
                                2
                                "Dark."
                                [ ExitAdded(
                                      LocationId "inn",
                                      { To = gone
                                        Label = "a door"
                                        Tags = Set.empty }
                                  )
                                  MapDrawn([ gone, 1, { X = 480.0; Y = 540.0 } ], [])
                                  PartyMoved(gone, [ mira ]) ] ]

                    let chart = chartOf broken
                    Expect.isFalse (chart.Places |> List.exists (fun place -> place.Id = gone)) "not told"
                    Expect.isTrue (chart.Places.Length > 0) "the rest is"
                } ]

          testList
              "may the party set out for a place"
              [ let barred pages toward =
                    let world = Evolve.ofPages pages
                    let visited = pages |> Seq.collect _.Events |> Evolve.visited
                    Travel.maySetOut (seen pages "" world) visited (LocationId toward)

                let onward =
                    pages
                    @ [ page 2 "The wheel turns." [ PartyMoved(LocationId "mill", [ mira ]) ]
                        page 3 "Iron gates." [ PartyMoved(LocationId "fort", [ mira ]) ] ]

                test "a place next to here, and no unvisited one further off" {
                    Expect.equal (barred pages "mill") (Ok()) "next to the inn"
                    Expect.equal (barred pages "farm") (Error Travel.NotNextToHere) "heard of only"
                    Expect.equal (barred pages "crypt") (Error Travel.NotNextToHere) "a hidden way is no way"
                    Expect.equal (barred onward "farm") (Error Travel.NotNextToHere) "next to the mill, not to the fort"
                }

                test
                    "a place found from a roadside is in reach once they have gone on: the map shows no roadside (#479)" {
                    let stop =
                        match location "stop" "Roadside" [ "inn", []; "hut", [] ] with
                        | LocationCreated place ->
                            LocationCreated
                                { place with
                                    Tags = Set.singleton World.roadside }
                        | other -> other

                    let way toward =
                        { To = LocationId toward
                          Label = "a track"
                          Tags = Set.empty }

                    let gone =
                        pages
                        @ [ page
                                2
                                "A track leads to a hut."
                                [ location "hut" "Hut" [ "stop", [] ]
                                  stop
                                  ExitAdded(LocationId "inn", way "stop")
                                  PartyMoved(LocationId "stop", [ mira ]) ]
                            page 3 "Back." [ PartyMoved(LocationId "inn", [ mira ]) ] ]

                    Expect.equal (barred gone "hut") (Ok()) "past the roadside"

                    let cut =
                        RoadStopped
                            { Kind = RoadKind.Need
                              Place = LocationId "stop"
                              From = LocationId "inn"
                              Next = LocationId "hut"
                              Goal = LocationId "hut"
                              Row = None
                              At = GameTime 0 }

                    Expect.equal
                        (barred (gone @ [ page 4 "" [ PartyMoved(LocationId "ford", [ mira ]); cut ] ]) "hut")
                        (Error Travel.NotNextToHere)
                        "the end of the road itself: only from its other end, as ever"
                }

                test "a hidden way stays hidden when the party went the long way round" {
                    let shortcut =
                        ExitAdded(
                            LocationId "ford",
                            { To = LocationId "mill"
                              Label = "a hidden path"
                              Tags = set [ "hidden" ] }
                        )

                    // From the mill straight back to the ford: one move over two open ways.
                    let back = page 3 "Home." [ PartyMoved(LocationId "ford", [ mira ]) ]

                    let walked =
                        pages
                        @ [ page 2 "The wheel turns." [ shortcut; PartyMoved(LocationId "mill", [ mira ]) ]; back ]

                    Expect.equal ((find "ford" (chartOf walked)).Ways |> List.map _.To) [ LocationId "inn" ] "not told"
                }

                test "a place's kind shows once the party has been there or a page has named it" {
                    let kinds pages =
                        let judged =
                            page
                                2
                                "They rest."
                                [ for id in [ "inn"; "ford"; "mill" ] -> KindJudged(LocationId id, PlaceKind.Water) ]

                        (chartOf (pages @ [ judged ])).Places
                        |> List.choose (fun place -> place.Kind |> Option.map (fun _ -> Id.location place.Id))

                    let unnamed = pages |> List.map (fun page -> { page with Page.Narration = "On." })
                    Expect.equal (kinds unnamed) [ "ford"; "inn" ] "where they have been"
                    let mill = (find "mill" (chartOf pages)).Name
                    let named = unnamed @ [ page 3 $"They see {mill}." [] ]
                    Expect.equal (kinds named) [ "ford"; "inn"; "mill" ] "and what a page has named"
                }

                test "one word of a name is not the place" {
                    let spoken = pages @ [ page 2 "They speak of Iron." [] ]

                    Expect.isFalse
                        ((chartOf spoken).Places |> List.exists (fun place -> place.Name = "Iron Fort"))
                        "iron"

                    let named = pages @ [ page 2 "They speak of the Iron Fort." [] ]

                    Expect.isTrue
                        ((chartOf named).Places |> List.exists (fun place -> place.Name = "Iron Fort"))
                        "in full"
                }

                test "any place the party has been to, however far" {
                    Expect.equal (barred onward "ford") (Ok()) "three ways back"
                    Expect.equal (barred onward "fort") (Error Travel.AlreadyThere) "here"
                }

                test "not back when no way they know leads there" {
                    let swept = pages @ [ page 2 "Dark." [ PartyMoved(LocationId "crypt", [ mira ]) ] ]
                    Expect.equal (barred swept "ford") (Ok()) "the crypt has a way back to the inn"

                    let lost =
                        pages
                        @ [ page 2 "Dark." [ location "pit" "The Pit" []; PartyMoved(LocationId "pit", [ mira ]) ] ]

                    Expect.equal (barred lost "ford") (Error Travel.NoWayBack) "no way out of the pit"
                }

                test "not in a fight" {
                    let fight =
                        page
                            2
                            "Knives."
                            [ FightBegan
                                  { Round = 1
                                    Order = []
                                    Timers = []
                                    StartedOnPage = 2
                                    Fled = None
                                    Edges = None } ]

                    Expect.equal (barred (pages @ [ fight ]) "ford") (Error Travel.InAFight) "the fight comes first"
                }

                test "not when every living hero is down (#544)" {
                    let fallen life =
                        { Fixture.world with
                            Combat = None
                            Characters =
                                Fixture.world.Characters
                                |> Map.map (fun who hero ->
                                    { hero with
                                        Life = if who = mira then life else Down }) }

                    let barred world = Travel.maySetOut (seen [] "" world) Set.empty (LocationId "anywhere")
                    Expect.equal (barred (fallen Down)) (Error Travel.NobodyStands) "nobody can walk"
                    Expect.equal (barred (fallen Dead)) (Error Travel.NobodyStands) "nor beside the dead"
                    Expect.equal (barred (fallen Alive)) (Error Travel.NotNextToHere) "one on her feet: the ways decide"
                }

                test "not once the tale is over" {
                    let dead =
                        { Fixture.world with
                            Characters = Fixture.world.Characters |> Map.map (fun _ who -> { who with Life = Dead }) }

                    Expect.equal
                        (Travel.maySetOut (seen [] "" dead) Set.empty (LocationId "anywhere"))
                        (Error Travel.TaleOver)
                        "the whole party is dead"
                } ] ]
