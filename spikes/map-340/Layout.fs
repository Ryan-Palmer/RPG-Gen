/// #340: where each place stands on the map's sheet. Pure: the same places, ways and seed give the same spots.
/// `add` never moves a spot or a bend that is already there; it only finds room for what is new. A place with no room
/// left stands inside the one it is joined to (`Inside`), as a room does, and is told on that place's slip. The first
/// `Sure` places always get a spot if there is room; after them only one that harms nothing on the sheet does.
module RPGGen.Layout

type Spot = { X: float; Y: float }

type Box =
    { Left: float
      Top: float
      Right: float
      Bottom: float }

/// A way, its ends in order, so that (a, b) and (b, a) are one road.
type Way = string * string

let way (first: string) (second: string) : Way = if first <= second then first, second else second, first

type Sheet =
    {
        Seed: int
        Sure: int
        Letters: Map<string, int> // how long each place's name is
        Spots: Map<string, Spot>
        /// How far each road leans to one side, as a share of its length.
        Bends: Map<Way, float>
        Inside: Map<string, string>
    }

let empty sure seed =
    { Seed = seed
      Sure = sure
      Letters = Map.empty
      Spots = Map.empty
      Bends = Map.empty
      Inside = Map.empty }

// ---------- the sheet: 1500 by 940, two pages, as the mock-up draws it ----------

let private frame =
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

/// How far apart two joined places like to be: a whole map laid out at once spreads over the sheet; in play, places
/// come one by one and nobody knows how many, so they stand closer.
let private strideFor standing fresh =
    if standing > 0 then 215.0 else sqrt (1.1e6 / float (max 1 fresh)) |> max 215.0 |> min 280.0

/// The lines a name is written on: long names break at about 18 letters.
let lines letters = max 1 ((letters + 17) / 18)

/// The room a place's drawing takes, and the room its name takes under it.
let drawing (spot: Spot) =
    { Left = spot.X - 56.0
      Top = spot.Y - 60.0
      Right = spot.X + 56.0
      Bottom = spot.Y + 22.0 }

/// Half a letter is at most 5.9 wide in the book's type at this size (measured over 3,200 names).
let name (letters: int) (spot: Spot) =
    let rows = lines letters
    let half = (float letters / float rows + (if rows > 1 then 4.0 else 0.0)) * 5.9 + 3.0

    { Left = spot.X - half
      Top = spot.Y + 22.0
      Right = spot.X + half
      Bottom = spot.Y + 28.0 + 20.0 * float rows }

let private both (letters: int) (spot: Spot) =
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

let private within (outer: Box) (inner: Box) =
    inner.Left >= outer.Left
    && inner.Right <= outer.Right
    && inner.Top >= outer.Top
    && inner.Bottom <= outer.Bottom

let apart (first: Spot) (second: Spot) =
    sqrt ((first.X - second.X) ** 2.0 + (first.Y - second.Y) ** 2.0)

// ---------- roads ----------

let private side (first: Spot) (second: Spot) (third: Spot) =
    (second.X - first.X) * (third.Y - first.Y) - (second.Y - first.Y) * (third.X - first.X)

let private cross (a: Spot, b: Spot) (c: Spot, d: Spot) =
    side a b c * side a b d < 0.0 && side c d a * side c d b < 0.0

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
let road (first: Spot) (second: Spot) (bend: float) =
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
let roadOf (sheet: Sheet) (first, second) =
    road sheet.Spots[first] sheet.Spots[second] sheet.Bends[first, second]

// ---------- finding a spot ----------

/// A place that stands somewhere, with the room it takes.
type private Stood = { Id: string; At: Spot; Room: Box }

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
let private cost (stride: float) (stood: Stood array) (roads: (string * string * Spot * Spot) array) (friends: Set<string>) (room: Box) (spot: Spot) =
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
                            ((end'.X - friend.At.X) * (spot.X - friend.At.X) + (end'.Y - friend.At.Y) * (spot.Y - friend.At.Y))
                            / long

                        max 0.0 (turn - 0.8) * 10.0)

            far * far * (if far > 0.0 then 5.0 else 9.0) + 10.0 * crossed + fault * (over + float under) + narrow)

    let under =
        roads |> Array.sumBy (fun (_, _, start, finish) -> if through room (start, finish) then fault else 0.0)

    let crowd =
        stood
        |> Array.sumBy (fun other ->
            if friends.Contains other.Id then 0.0 else max 0.0 (1.0 - apart spot other.At / (stride * 1.15)) * 2.5)

    ownRoads + under + crowd

let private roadsOf (ways: Set<Way>) (stood: Stood array) =
    let at = stood |> Array.map (fun place -> place.Id, place.At) |> Map.ofArray

    ways
    |> Seq.choose (fun (first, second) ->
        Option.map2 (fun start finish -> first, second, start, finish) (at.TryFind first) (at.TryFind second))
    |> Array.ofSeq

let private friendsOf (ways: Set<Way>) (id: string) =
    ways
    |> Seq.choose (fun (first, second) ->
        if first = id then Some second
        elif second = id then Some first
        else None)
    |> Set.ofSeq

/// The best free spot for one place among those that stand; None when there is no room.
let private best (sure: int) (stride: float) (seed: int) (ways: Set<Way>) (letters: Map<string, int>) (stood: Stood array) (id: string) =
    let friends = friendsOf ways id
    let roads = roadsOf ways stood
    let settled = stood |> Array.exists (fun other -> friends.Contains other.Id)
    let limit = if stood.Length < sure then infinity else fault

    grid
    |> Array.indexed
    |> Array.choose (fun (index, spot) ->
        let room = both letters[id] spot

        if
            within frame room
            && not (kept |> List.exists (touch room))
            && not (stood |> Array.exists (fun other -> touch room other.Room))
        then
            // The first place, and one joined to nothing, stands near the middle of a page.
            let middle = min (apart spot { X = 480.0; Y = 540.0 }) (apart spot { X = 1000.0; Y = 440.0 }) / stride

            let cost = cost stride stood roads friends room spot
            if cost < limit then Some(cost + 0.25 * noise seed index + (if settled then 0.05 else 1.0) * middle, spot, room) else None
        else
            None)
    |> function
        | [||] -> None
        | free ->
            let cost, spot, room = free |> Array.minBy (fun (cost, _, _) -> cost)
            Some(cost, { Id = id; At = spot; Room = room })

/// The new places in the order to set them down: always one joined to a place that stands already, if there is one,
/// and of those the one with the most ways.
[<TailCall>]
let rec private order (ways: Set<Way>) (stood: Set<string>) (left: Set<string>) (sorted: string list) =
    if left.IsEmpty then
        List.rev sorted
    else
        let next =
            left
            |> Seq.maxBy (fun id ->
                let friends = friendsOf ways id
                (Set.intersect friends stood).Count > 0, friends.Count, id)

        order ways (stood.Add next) (left.Remove next) (next :: sorted)

/// Set the new places down one after another, then let each look again now that the others stand, four times.
let private attempt (sure: int) (stride: float) (ways: Set<Way>) (letters: Map<string, int>) (old: Stood array) (fresh: string list) (seed: int) =
    let first =
        fresh
        |> List.fold (fun stood id -> best sure stride seed ways letters stood id |> Option.fold (fun all (_, place) -> Array.append all [| place |]) stood) old

    let again (stood: Stood array) =
        fresh
        |> List.fold
            (fun stood id ->
                let others = stood |> Array.filter (fun place -> place.Id <> id)
                best sure stride seed ways letters others id |> Option.fold (fun _ (_, place) -> Array.append others [| place |]) stood)
            stood

    let settled = if fresh.Length = 1 then first else Seq.init 4 ignore |> Seq.fold (fun stood () -> again stood) first
    let roads = roadsOf ways settled

    let total =
        settled
        |> Array.sumBy (fun place ->
            cost
                stride
                (settled |> Array.filter (fun other -> other.Id <> place.Id))
                (roads |> Array.filter (fun (first, second, _, _) -> first <> place.Id && second <> place.Id))
                (friendsOf ways place.Id)
                place.Room
                place.At)

    old.Length + fresh.Length - settled.Length, total, settled

/// Does a road as drawn run under the title or the compass, or off the sheet?
let private lost (line: Spot list) =
    line |> List.exists (inBox frame >> not)
    || corners |> List.exists (fun corner -> line |> List.pairwise |> List.exists (through corner))

let private bendFor (sheet: Sheet) (first, second) =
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
        |> List.map (fun (id, spot) -> both sheet.Letters[id] spot)

    let flip = if noise sheet.Seed sheet.Bends.Count < 0.5 then 1.0 else -1.0

    let (faults, _), bend =
        bends
        |> List.map ((*) flip)
        |> List.map (fun bend ->
            let line = road start finish bend
            let over = rooms |> List.filter (fun room -> line |> List.pairwise |> List.exists (through room)) |> List.length
            (10 * (others |> List.sumBy (meets line)) + 7 * over + (if lost line then 7 else 0), abs bend), bend)
        |> List.min

    // On a full sheet a road that would cross something is not drawn: the slip still tells the way.
    if faults > 0 && sheet.Spots.Count > sheet.Sure then None else Some bend

/// Find room for new places (a name and the letters in it) and new ways. Whole maps and one new place use this alike.
let add (places: (string * int) list) (ways: (string * string) list) (sheet: Sheet) : Sheet =
    let letters = places |> List.fold (fun all (id, count) -> Map.add id count all) sheet.Letters

    // A way to a place that stands inside another leads to that other place.
    let host inside id = Map.tryFind id inside |> Option.defaultValue id

    let hosted inside =
        ways
        |> List.map (fun (first, second) -> way (host inside first) (host inside second))
        |> List.filter (fun (first, second) -> first <> second)

    let known =
        Set.union (sheet.Bends |> Map.keys |> Set.ofSeq) (Set.ofList (hosted sheet.Inside))

    let old =
        sheet.Spots
        |> Map.toArray
        |> Array.map (fun (id, spot) ->
            { Id = id
              At = spot
              Room = both letters[id] spot })

    let fresh = order known (sheet.Spots |> Map.keys |> Set.ofSeq) (places |> List.map fst |> Set.ofList) []

    let _, _, settled =
        [ for start in 1 .. (if fresh.Length > 1 then 6 else 1) -> attempt sheet.Sure (strideFor old.Length fresh.Length) known letters old fresh (sheet.Seed + start * 101) ]
        |> List.minBy (fun (without, total, _) -> without, total)

    let spots = settled |> Array.map (fun place -> place.Id, place.At) |> Map.ofArray

    // No room: inside the first standing place it is joined to, by any number of steps, else the first place of all.
    let inside =
        fresh
        |> List.filter (spots.ContainsKey >> not)
        |> List.fold
            (fun inside id ->
                let near = friendsOf known id |> Seq.map (host inside) |> Seq.tryFind spots.ContainsKey
                inside |> Map.add id (near |> Option.defaultWith (fun () -> spots |> Map.keys |> Seq.head)))
            sheet.Inside

    let placed =
        { sheet with
            Letters = letters
            Spots = spots
            Inside = inside }

    Set.union known (Set.ofList (hosted inside))
    |> Seq.filter (fun (first, second) ->
        spots.ContainsKey first && spots.ContainsKey second && not (sheet.Bends.ContainsKey(first, second)))
    |> Seq.fold (fun sheet way -> bendFor sheet way |> Option.fold (fun sheet bend -> { sheet with Bends = sheet.Bends.Add(way, bend) }) sheet) placed

// ---------- what is wrong with a sheet ----------

/// Names or drawings that touch, or stand in the fold, under the title or the compass, or off the sheet. Must be [].
let faults (sheet: Sheet) =
    let rooms = sheet.Spots |> Map.toList |> List.map (fun (id, spot) -> id, both sheet.Letters[id] spot)

    [ for index, (id, room) in List.indexed rooms do
          if not (within frame room) then
              $"{id} is off the sheet"

          if kept |> List.exists (touch room) then
              $"{id} is in the fold, under the title or under the compass"

          for other, otherRoom in rooms |> List.skip (index + 1) do
              if touch room otherRoom then
                  $"{id} touches {other}" ]

/// Pairs of roads that cross as drawn (roads that share an end are left out).
let crossings (sheet: Sheet) =
    let roads = sheet.Bends |> Map.toList |> List.map (fun (way, _) -> way, roadOf sheet way)

    [ for index, ((first, second), line) in List.indexed roads do
          for (one, other), otherLine in roads |> List.skip (index + 1) do
              if Set.count (Set.ofList [ first; second; one; other ]) = 4 && meets line otherLine > 0 then
                  (first, second), (one, other) ]

/// Roads that run under the title or the compass, or off the sheet.
let lostRoads (sheet: Sheet) =
    [ for way, _ in Map.toList sheet.Bends do
          if lost (roadOf sheet way) then
              way ]

/// Roads drawn over a place they do not lead to: over its name, and over its drawing.
let overNames, overDrawings =
    let over (box: string -> Spot -> Sheet -> Box) (sheet: Sheet) =
        [ for way, _ in Map.toList sheet.Bends do
              let line = roadOf sheet way |> List.pairwise

              for id, spot in Map.toList sheet.Spots do
                  if id <> fst way && id <> snd way && line |> List.exists (through (box id spot sheet)) then
                      way, id ]

    over (fun id spot sheet -> name sheet.Letters[id] spot), over (fun _ spot _ -> drawing spot)
