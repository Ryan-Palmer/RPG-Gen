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
                    test $"made-up country {seed}: nothing touches, crosses the fold or leaves the sheet" {
                        let letters, ways = country seed 14
                        let sheet = Layout.add seed letters ways Layout.empty
                        Expect.equal (faults letters sheet) [] "no faults"

                        for id in letters.Keys do
                            Expect.isTrue
                                (sheet.Spots.ContainsKey id || sheet.Inside.ContainsKey id)
                                $"{id} is on the sheet or told on another's slip"

                        for host in sheet.Inside.Values do
                            Expect.isTrue (sheet.Spots.ContainsKey host) "a slip belongs to a place on the sheet"
                    }

                    test $"made-up country {seed}: nothing moves as it grows, and the party stands on no name" {
                        let whole = country seed 18

                        [ 1..18 ]
                        |> List.fold
                            (fun (sheet: Layout.Sheet) count ->
                                let letters, ways = partOf count whole
                                let grown = Layout.add seed letters ways sheet

                                for KeyValue(id, spot) in sheet.Spots do
                                    Expect.equal grown.Spots[id] spot "a place keeps its spot"

                                for KeyValue(way, bend) in sheet.Bends do
                                    Expect.equal grown.Bends[way] bend "a road keeps its bend"

                                for KeyValue(id, host) in sheet.Inside do
                                    Expect.equal grown.Inside[id] host "a place told on a slip stays there"

                                Expect.equal (faults letters grown) [] "no faults"

                                for KeyValue(here, _) in grown.Spots do
                                    let party = Layout.standing letters grown here |> Option.get

                                    for KeyValue(id, spot) in grown.Spots do
                                        if id <> here then
                                            Expect.isFalse
                                                (Layout.touch (Layout.figures party) (Layout.room letters[id] spot))
                                                $"the party at {here} stands clear of {id}"

                                grown)
                            Layout.empty
                        |> ignore
                    }

                test "the same country is laid out the same way twice" {
                    let letters, ways = country 3 14

                    Expect.equal
                        (Layout.add 3 letters ways Layout.empty)
                        (Layout.add 3 letters ways Layout.empty)
                        "same"
                }

                test "a crowd: what has no room is told on the slip of a place it is joined to" {
                    let letters, ways = country 5 45
                    let sheet = Layout.add 5 letters ways Layout.empty
                    Expect.equal (faults letters sheet) [] "no faults"
                    Expect.isNonEmpty sheet.Inside "45 do not fit"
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
                    let store pages = Chart.drawn (List.truncate (List.length pages - 1) pages) pages

                    let keep pages =
                        match store pages with
                        | None -> pages
                        | Some event ->
                            let last = List.last pages

                            List.truncate (pages.Length - 1) pages
                            @ [ { last with
                                    Events = last.Events @ [ event ] } ]

                    let first = keep (List.truncate 1 pages)
                    let second = keep (first @ [ pages[1] ])
                    Expect.isNone (Chart.drawn second (second @ [ page 2 "They rest." [] ])) "nothing new to store"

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
                    let event = Chart.drawn pages (pages @ [ next ]) |> Option.get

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
                                    Fled = None } ]

                    Expect.equal (barred (pages @ [ fight ]) "ford") (Error Travel.InAFight) "the fight comes first"
                } ] ]
