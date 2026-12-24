/// Where each place stands on the sheets of the book's map (#340, docs/design/map.md). Pure: the same places, ways and seed
/// give the same spots. `add` never moves what is there already; it only finds room for what is new. A place belongs to one
/// sheet: the one of a place it is joined to, while that has room, and else a later one.
module RPGGen.Core.Layout

type Spot = { X: float; Y: float }

type Box =
    { Left: float
      Top: float
      Right: float
      Bottom: float }

/// A way, its ends in order, so that (a, b) and (b, a) are one road.
type Way = LocationId * LocationId

let way (first: LocationId) (second: LocationId) : Way = if first <= second then first, second else second, first

type Sheet =
    {
        Spots: Map<LocationId, Spot>
        /// How far each road leans to one side, as a share of its length. A way with no road here is told on the slips only.
        Bends: Map<Way, float>
    }

let private empty = { Spots = Map.empty; Bends = Map.empty }

/// The book's sheets by number, from 1. A way between two sheets has no road; both slips tell it.
type Sheets = Map<int, Sheet>

/// The most places on one sheet: with more, roads begin to cross (map.md, section 8).
let private full = 14

/// Up to here a sheet may hold a road that crosses something; after it such a road is only told on the slips.
let private sure = 6

// ---------- the sheet: 1500 by 940, two pages, as web/src/map.ts draws it ----------

let frame =
    { Left = 54.0
      Top = 54.0
      Right = 1446.0
      Bottom = 886.0 }

/// The title and the compass: no place stands here, and no road runs under them.
let private corners =
    [ { Left = 46.0
        Top = 46.0
        Right = 452.0
        Bottom = 256.0 }
      { Left = 1284.0
        Top = 692.0
        Right = 1454.0
        Bottom = 894.0 } ]

/// Nothing stands here: the fold (roads do cross it), the title and the compass.
let kept =
    { Left = 734.0
      Top = 0.0
      Right = 766.0
      Bottom = 940.0 }
    :: corners

/// How far apart two joined places like to be.
let private stride = 215.0

/// The lines a name is written on: long names break at about 18 letters.
let private lines letters = max 1 ((letters + 17) / 18)

/// The room a place's drawing takes, and the room its name takes under it.
let private drawing (spot: Spot) =
    { Left = spot.X - 56.0
      Top = spot.Y - 60.0
      Right = spot.X + 56.0
      Bottom = spot.Y + 22.0 }

/// Half a letter is at most 5.9 wide in the book's type at this size (measured over 3,200 names).
let private name (letters: int) (spot: Spot) =
    let rows = lines letters
    let half = (float letters / float rows + (if rows > 1 then 4.0 else 0.0)) * 5.9 + 3.0

    { Left = spot.X - half
      Top = spot.Y + 22.0
      Right = spot.X + half
      Bottom = spot.Y + 28.0 + 20.0 * float rows }

/// The room a place takes: its drawing and its name.
let room (letters: int) (spot: Spot) =
    let picture, words = drawing spot, name letters spot

    { Left = min picture.Left words.Left
      Top = picture.Top
      Right = max picture.Right words.Right
      Bottom = words.Bottom }

let touch (first: Box) (second: Box) =
    first.Left < second.Right
    && second.Left < first.Right
    && first.Top < second.Bottom
    && second.Top < first.Bottom

let within (outer: Box) (inner: Box) =
    inner.Left >= outer.Left
    && inner.Right <= outer.Right
    && inner.Top >= outer.Top
    && inner.Bottom <= outer.Bottom

let private apart (first: Spot) (second: Spot) = sqrt ((first.X - second.X) ** 2.0 + (first.Y - second.Y) ** 2.0)

// ---------- roads ----------

let private side (first: Spot) (second: Spot) (third: Spot) =
    (second.X - first.X) * (third.Y - first.Y) - (second.Y - first.Y) * (third.X - first.X)

let private cross (a: Spot, b: Spot) (c: Spot, d: Spot) = side a b c * side a b d < 0.0 && side c d a * side c d b < 0.0

let private inBox (box: Box) (spot: Spot) =
    spot.X > box.Left && spot.X < box.Right && spot.Y > box.Top && spot.Y < box.Bottom

/// Does a straight line run through a box?
let private through (box: Box) (first: Spot, second: Spot) =
    let corner x y = { X = x; Y = y }

    inBox box first
    || inBox box second
    || cross (first, second) (corner box.Left box.Top, corner box.Right box.Bottom)
    || cross (first, second) (corner box.Left box.Bottom, corner box.Right box.Top)

/// The road as it is drawn: from foot to foot, leaning to one side by `bend` of its length. Nine points.
let private road (first: Spot) (second: Spot) (bend: float) =
    let across, down = second.X - first.X, second.Y - first.Y

    [ for step in 0..8 do
          let part = float step / 8.0
          let lean = bend * 4.0 * part * (1.0 - part)

          { X = first.X + across * part - down * lean
            Y = first.Y + 14.0 + down * part + across * lean } ]

let private bends = [ 0.07; -0.07; 0.15; -0.15; 0.24; -0.24 ]

let private meets (first: Spot list) (second: Spot list) =
    first
    |> List.pairwise
    |> List.sumBy (fun one -> second |> List.pairwise |> List.filter (cross one) |> List.length)

/// The road between two places that stand on the sheet, as drawn.
let private roadOf (sheet: Sheet) (first, second) =
    road sheet.Spots[first] sheet.Spots[second] sheet.Bends[first, second]

/// The middle of the road between two places, when it is drawn on this sheet.
let halfway (sheet: Sheet) (from: LocationId) (toward: LocationId) : Spot option =
    let ends = way from toward

    if sheet.Bends.ContainsKey ends then roadOf sheet ends |> List.tryItem 4 else None

// ---------- finding a spot ----------

/// A place that stands somewhere, with the room it takes.
type private Stood = { Id: LocationId; At: Spot; Room: Box }

/// The least that one fault costs: a road over a place. A spot that costs less crosses nothing, and is near its friends.
let private fault = 7.0

let private grid =
    [| for y in 0..36 do
           for x in 0..62 do
               { X = 114.0 + 21.0 * float x
                 Y = 116.0 + 20.0 * float y } |]

let private noise (seed: int) (index: int) =
    let mixed = uint32 (seed * 7919 + index) * 2654435761u
    float ((mixed ^^^ (mixed >>> 15)) % 1000u) / 1000.0

/// What a place at `spot` would cost (less is better): roads that cross, roads through a drawing or a name, roads much
/// longer or shorter than a stride, two roads that leave one place side by side, and standing close to a stranger.
let private cost
    (stood: Stood array)
    (roads: (LocationId * LocationId * Spot * Spot) array)
    (friends: Set<LocationId>)
    (room: Box)
    (spot: Spot)
    =
    let own = stood |> Array.filter (fun other -> friends.Contains other.Id)

    let ownRoads =
        own
        |> Array.sumBy (fun friend ->
            let line = spot, friend.At
            let far = apart spot friend.At / stride - 1.0

            let crossed =
                roads
                |> Array.sumBy (fun (first, second, start, finish) ->
                    if first <> friend.Id && second <> friend.Id && cross line (start, finish) then 1.0 else 0.0)

            let over =
                stood
                |> Array.sumBy (fun other -> if other.Id <> friend.Id && through other.Room line then 1.0 else 0.0)

            let under = corners |> List.filter (fun corner -> through corner line) |> List.length

            let narrow =
                roads
                |> Array.sumBy (fun (first, second, start, finish) ->
                    if first <> friend.Id && second <> friend.Id then
                        0.0
                    else
                        let end' = if first = friend.Id then finish else start
                        let long = apart friend.At end' * apart friend.At spot + 1.0

                        let turn =
                            ((end'.X - friend.At.X) * (spot.X - friend.At.X)
                             + (end'.Y - friend.At.Y) * (spot.Y - friend.At.Y))
                            / long

                        max 0.0 (turn - 0.8) * 10.0)

            far * far * (if far > 0.0 then 5.0 else 9.0)
            + 10.0 * crossed
            + fault * (over + float under)
            + narrow)

    let under =
        roads
        |> Array.sumBy (fun (_, _, start, finish) -> if through room (start, finish) then fault else 0.0)

    let crowd =
        stood
        |> Array.sumBy (fun other ->
            if friends.Contains other.Id then
                0.0
            else
                max 0.0 (1.0 - apart spot other.At / (stride * 1.15)) * 2.5)

    ownRoads + under + crowd

let private roadsOf (ways: Set<Way>) (stood: Stood array) =
    let at = stood |> Array.map (fun place -> place.Id, place.At) |> Map.ofArray

    ways
    |> Seq.choose (fun (first, second) ->
        Option.map2 (fun start finish -> first, second, start, finish) (at.TryFind first) (at.TryFind second))
    |> Array.ofSeq

let private friendsOf (ways: Set<Way>) (id: LocationId) =
    ways
    |> Seq.choose (fun (first, second) ->
        if first = id then Some second
        elif second = id then Some first
        else None)
    |> Set.ofSeq

/// The best free spot for one place among those that stand; None when there is no room.
let private best (seed: int) (ways: Set<Way>) (letters: Map<LocationId, int>) (stood: Stood array) (id: LocationId) =
    let friends = friendsOf ways id
    let roads = roadsOf ways stood
    let settled = stood |> Array.exists (fun other -> friends.Contains other.Id)

    grid
    |> Array.indexed
    |> Array.choose (fun (index, spot) ->
        let room = room letters[id] spot

        if
            within frame room
            && not (kept |> List.exists (touch room))
            && not (stood |> Array.exists (fun other -> touch room other.Room))
            && (stood.Length < sure
                || not (roads |> Array.exists (fun (_, _, start, finish) -> through room (start, finish))))
        then
            // The first place, and one joined to nothing, stands near the middle of a page.
            let middle = min (apart spot { X = 480.0; Y = 540.0 }) (apart spot { X = 1000.0; Y = 440.0 }) / stride

            let cost = cost stood roads friends room spot

            Some(
                cost + 0.25 * noise seed index + (if settled then 0.05 else 1.0) * middle,
                { Id = id; At = spot; Room = room }
            )
        else
            None)
    |> function
        | [||] -> None
        | free -> free |> Array.minBy fst |> snd |> Some

/// The new places in the order to set them down: always one joined to a place that stands already, if there is one,
/// and of those the one with the most ways.
[<TailCall>]
let rec private order (ways: Set<Way>) (stood: Set<LocationId>) (left: Set<LocationId>) (sorted: LocationId list) =
    if left.IsEmpty then
        List.rev sorted
    else
        let next =
            left
            |> Seq.maxBy (fun id ->
                let friends = friendsOf ways id
                (Set.intersect friends stood).Count > 0, friends.Count, id)

        order ways (stood.Add next) (left.Remove next) (next :: sorted)

/// Does a road as drawn run under the title or the compass, or off the sheet?
let private lost (line: Spot list) =
    line |> List.exists (inBox frame >> not)
    || corners |> List.exists (fun corner -> line |> List.pairwise |> List.exists (through corner))

let private bendFor (seed: int) (letters: Map<LocationId, int>) (sheet: Sheet) (first, second) =
    let start, finish = sheet.Spots[first], sheet.Spots[second]
    let ends = Set.ofList [ first; second ]

    let others =
        sheet.Bends
        |> Map.toList
        |> List.filter (fun ((one, other), _) -> not (ends.Contains one || ends.Contains other))
        |> List.map (fst >> roadOf sheet)

    let rooms =
        sheet.Spots
        |> Map.toList
        |> List.filter (fst >> ends.Contains >> not)
        |> List.map (fun (id, spot) -> room letters[id] spot)

    let flip = if noise seed sheet.Bends.Count < 0.5 then 1.0 else -1.0

    let (faults, _), bend =
        bends
        |> List.map ((*) flip)
        |> List.map (fun bend ->
            let line = road start finish bend

            let over =
                rooms
                |> List.filter (fun room -> line |> List.pairwise |> List.exists (through room))
                |> List.length

            (10 * (others |> List.sumBy (meets line)) + 7 * over + (if lost line then 7 else 0), abs bend), bend)
        |> List.min

    // On a full sheet a road that would cross something is not drawn: the slip still tells the way.
    if faults > 0 && sheet.Spots.Count > sure then None else Some bend

/// `sheet` with a spot for one more place, if there is room for it.
let private stand (seed: int) (letters: Map<LocationId, int>) (ways: Set<Way>) (id: LocationId) (sheet: Sheet) =
    if sheet.Spots.Count >= full then
        None
    else
        let stood =
            sheet.Spots
            |> Map.toArray
            |> Array.map (fun (id, spot) ->
                { Id = id
                  At = spot
                  Room = room letters[id] spot })

        best seed ways letters stood id
        |> Option.map (fun place ->
            { sheet with
                Spots = sheet.Spots.Add(id, place.At) })

/// Find room for the places that are on no sheet yet. `letters`: how long the name of every place shown is; `ways`: every
/// way shown; `region`: the region a place is in (#365), and no two share a sheet. Only a place too large for an empty
/// sheet is left out.
let add
    (region: LocationId -> 'region)
    (seed: int)
    (letters: Map<LocationId, int>)
    (ways: Set<Way>)
    (sheets: Sheets)
    : Sheets =
    let standing = sheets.Values |> Seq.collect _.Spots.Keys |> Set.ofSeq
    let missing = letters |> Map.keys |> Seq.filter (standing.Contains >> not) |> Set.ofSeq

    let settle (sheets: Sheets) id =
        let friends = friendsOf ways id
        let next = if sheets.IsEmpty then 1 else Seq.max sheets.Keys + 1

        let own =
            sheets
            |> Map.toList
            |> List.filter (fun (_, sheet) -> sheet.Spots.Keys |> Seq.exists (fun other -> region other = region id))

        let near =
            own |> List.filter (fun (_, sheet) -> friends |> Set.exists sheet.Spots.ContainsKey) |> List.map fst

        near @ (own |> List.tryLast |> Option.map fst |> Option.toList) @ [ next ]
        |> List.distinct
        |> List.tryPick (fun number ->
            sheets.TryFind number
            |> Option.defaultValue empty
            |> stand (seed + number) letters ways id
            |> Option.map (fun sheet -> sheets.Add(number, sheet)))
        |> Option.defaultValue sheets

    let roads number (sheet: Sheet) =
        ways
        |> Set.filter (fun (first, second) ->
            sheet.Spots.ContainsKey first
            && sheet.Spots.ContainsKey second
            && not (sheet.Bends.ContainsKey(first, second)))
        |> Seq.fold
            (fun sheet way ->
                bendFor (seed + number) letters sheet way
                |> Option.fold
                    (fun sheet bend ->
                        { sheet with
                            Bends = sheet.Bends.Add(way, bend) })
                    sheet)
            sheet

    order ways standing missing [] |> List.fold settle sheets |> Map.map roads

// ---------- the party ----------

/// The room the party's figures take when they stand at `spot`.
let figures (spot: Spot) =
    { Left = spot.X - 26.0
      Top = spot.Y - 46.0
      Right = spot.X + 26.0
      Bottom = spot.Y + 18.0 }

/// Where the party's figures stand at a place: on its right, on its left or, when a neighbour or the edge is in the way of
/// both, in front of its own drawing, where nothing else is.
let standing (letters: Map<LocationId, int>) (sheet: Sheet) (here: LocationId) : Spot option =
    sheet.Spots.TryFind here
    |> Option.map (fun spot ->
        let beside = [ 88.0; -88.0 ] |> List.map (fun aside -> { X = spot.X + aside; Y = spot.Y - 4.0 })

        let free at =
            let taken = figures at

            within frame taken
            && not (kept |> List.exists (touch taken))
            && not (sheet.Spots |> Map.exists (fun id other -> id <> here && touch taken (room letters[id] other)))

        beside |> List.tryFind free |> Option.defaultValue { X = spot.X + 30.0; Y = spot.Y - 4.0 })
