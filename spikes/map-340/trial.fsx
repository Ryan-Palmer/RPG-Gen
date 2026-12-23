// #340 offline (no model): does Layout.fs hold? Made-up worlds of 5, 14 and 30 places, laid out all at once and one
// place at a time, and the shapes of the saved stories (shapes.fsx), page by page as they were played.
// Writes the numbers to the screen and the sheets to draw to <out>/sheets.json.
// Usage: dotnet fsi --optimize+ spikes/map-340/trial.fsx <shapes.json> <out folder> [<worlds of each kind, 40>] [<places sure of a spot, 6>]
#load "Layout.fs"

open System
open System.IO
open System.Text.Json
open RPGGen

type Batch = { Places: (string * int) list; Ways: (string * string) list }

let id (index: int) = $"p{index:D2}"

// ---------- made-up worlds ----------

/// Places on an unseen sheet, each joined to its nearest earlier one, then a few more short ways: a land as it could be,
/// so few of its roads need to cross. `loose`: the extra ways join any two places, as #327's roll might.
let world (loose: bool) (count: int) (seed: int) =
    let rng = Random(seed * 1000 + count)
    let hidden = List.init count (fun _ -> { Layout.X = rng.NextDouble() * 1.6; Layout.Y = rng.NextDouble() })
    let pairs = [ for second in 1 .. count - 1 do for first in 0 .. second - 1 -> first, second ]
    let far (first, second) = Layout.apart hidden[first] hidden[second]

    let tree =
        [ for second in 1 .. count - 1 -> [ for first in 0 .. second - 1 -> first, second ] |> List.minBy far ]

    let extra =
        pairs
        |> List.except tree
        |> List.sortBy (if loose then (fun _ -> rng.NextDouble()) else far)
        |> List.truncate (count * 2 / 5)

    { Places = List.init count (fun index -> id index, 8 + rng.Next 14)
      Ways = tree @ extra |> List.map (fun (first, second) -> id first, id second) }

/// The same world one place at a time, each with its ways to the places before it.
let oneByOne (world: Batch) =
    world.Places
    |> List.map (fun (place, letters) ->
        { Places = [ (place, letters) ]
          Ways = world.Ways |> List.filter (fun (first, second) -> max first second = place) })

/// The mock-up's own world, whose spots were set by hand.
let mockUp =
    let names = [ "ferry", 11; "heron", 17; "mill", 11; "wood", 8; "aunts", 14; "quarry", 15; "adit", 9; "potter", 12; "abbey", 9; "town", 10; "pans", 13; "gull", 9; "beacon", 11; "light", 16 ]

    { Places = names
      Ways =
        [ "ferry", "heron"; "ferry", "mill"; "ferry", "potter"; "heron", "wood"; "heron", "aunts"; "wood", "quarry"; "quarry", "mill"
          "quarry", "adit"; "mill", "adit"; "mill", "abbey"; "potter", "abbey"; "potter", "town"; "potter", "gull"; "town", "pans"
          "town", "gull"; "abbey", "beacon"; "beacon", "light"; "gull", "light" ] }

// ---------- laying out, and what came of it ----------

type Result =
    { Set: string
      Number: int
      Sheet: Layout.Sheet
      Moved: int
      Crossings: int
      OverNames: int
      OverDrawings: int
      Lost: int
      Undrawn: int
      Longest: float
      Slowest: float }

/// Lay the batches out one after another, and count any spot or bend that a later batch changed.
let layOut (sure: int) (set: string) (number: int) (batches: Batch list) =
    let sheet, (moved, slowest) =
        batches
        |> List.fold
            (fun (sheet: Layout.Sheet, (moved, slowest)) batch ->
                let clock = Diagnostics.Stopwatch.StartNew()
                let next = Layout.add batch.Places batch.Ways sheet
                let taken = clock.Elapsed.TotalMilliseconds

                let changed =
                    (sheet.Spots |> Map.filter (fun id spot -> next.Spots.TryFind id <> Some spot)).Count
                    + (sheet.Bends |> Map.filter (fun way bend -> next.Bends.TryFind way <> Some bend)).Count

                next, (moved + changed, max slowest taken))
            (Layout.empty sure number, (0, 0.0))

    let host id = Map.tryFind id sheet.Inside |> Option.defaultValue id

    // Ways between two places on the sheet that got no road, so only the slip tells them.
    let undrawn =
        batches
        |> List.collect _.Ways
        |> List.map (fun (first, second) -> Layout.way (host first) (host second))
        |> List.distinct
        |> List.filter (fun (first, second) -> first <> second && not (sheet.Bends.ContainsKey(first, second)))

    { Set = set
      Number = number
      Sheet = sheet
      Moved = moved
      Crossings = (Layout.crossings sheet).Length
      OverNames = (Layout.overNames sheet).Length
      OverDrawings = (Layout.overDrawings sheet).Length
      Lost = (Layout.lostRoads sheet).Length
      Undrawn = undrawn.Length
      Longest = sheet.Bends |> Map.keys |> Seq.map (fun (first, second) -> Layout.apart sheet.Spots[first] sheet.Spots[second]) |> Seq.fold max 0.0
      Slowest = slowest }

let at (share: float) (values: float list) =
    let sorted = List.sort values
    sorted[min (sorted.Length - 1) (int (share * float sorted.Length))]

let report (results: Result list) =
    for set, group in results |> List.groupBy _.Set do
        let three name (value: Result -> float) =
            let values = group |> List.map value
            $"{name} {at 0.5 values:F0}/{at 0.9 values:F0}/{List.max values:F0}"

        let faulty = group |> List.filter (fun result -> not (Layout.faults result.Sheet).IsEmpty) |> List.length
        let clean = group |> List.filter (fun result -> result.Crossings + result.OverNames + result.Lost = 0) |> List.length

        printfn
            $"""{set}: {group.Length} maps | touching or in the fold {faulty}, moved {group |> List.sumBy _.Moved} | clean {clean} | p50/p90/most: {three "ways" (fun result -> float result.Sheet.Bends.Count)}, {three "crossings" (fun result -> float result.Crossings)}, {three "names crossed" (fun result -> float result.OverNames)}, {three "drawings crossed" (fun result -> float result.OverDrawings)}, {three "roads under the title or off the sheet" (fun result -> float result.Lost)}, {three "ways with no road" (fun result -> float result.Undrawn)}, {three "no room" (fun result -> float result.Sheet.Inside.Count)}, {three "longest road" _.Longest}, {three "slowest step ms" _.Slowest}"""

let shapesPath, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let worlds = if fsi.CommandLineArgs.Length > 3 then int fsi.CommandLineArgs[3] else 40
let sure = if fsi.CommandLineArgs.Length > 4 then int fsi.CommandLineArgs[4] else 6

type Shape = { Places: int list list; Ways: int list list }

let saved =
    JsonSerializer.Deserialize<Shape list list>(File.ReadAllText shapesPath)
    |> List.distinct
    |> List.map (
        List.map (fun batch ->
            { Batch.Places = batch.Places |> List.map (fun place -> id place[0], place[1])
              Batch.Ways = batch.Ways |> List.map (fun way -> id way[0], id way[1]) })
    )

let sized (batches: Batch list) = batches |> List.sumBy _.Places.Length

let parallel' (work: (unit -> Result) list) = work |> Array.ofList |> Array.Parallel.map (fun run -> run ()) |> List.ofArray

// Alone, before the machine is busy: what the player would wait.
let alone count = layOut count "alone" 1

for count in [ 5; 14; 14; 30 ] do
    printfn $"{count} places at once, alone: {(alone count [ world false count 1 ]).Slowest:F0} ms"

let results =
    parallel'
        [ for loose, land in [ false, "near ways"; true, "any ways" ] do
              for count in [ 5; 14; 30 ] do
                  for seed in 1..worlds do
                      let made = world loose count seed
                      fun () -> layOut count $"{count} places, {land}, at once" seed [ made ]
                      fun () -> layOut sure $"{count} places, {land}, one by one" seed (oneByOne made)
          for seed in 1..worlds do
              fun () -> layOut 14 "the mock-up's world, at once" seed [ mockUp ]
          for number, story in List.indexed saved do
              let size = sized story
              let set = if size <= 5 then "1 to 5" elif size <= 14 then "6 to 14" elif size <= 30 then "15 to 30" else "over 30"
              fun () -> layOut sure $"saved stories, {set} places" number story ]

report results

let score (result: Result) = float (3 * result.Crossings + 3 * result.OverNames + 3 * result.Lost + result.OverDrawings) + result.Longest / 1000.0 - float result.Sheet.Bends.Count / 10.0

let sheet (rank: string) (result: Result) =
    {| Set = result.Set
       Rank = rank
       Number = result.Number
       Crossings = result.Crossings
       OverNames = result.OverNames
       Lost = result.Lost
       NoRoom = result.Sheet.Inside.Count
       Places = [ for KeyValue(id, spot) in result.Sheet.Spots -> {| Id = id; Letters = result.Sheet.Letters[id]; X = spot.X; Y = spot.Y |} ]
       Roads = [ for KeyValue((first, second), bend) in result.Sheet.Bends -> {| From = first; To = second; Bend = bend |} ] |}

let drawn =
    [ for _, group in results |> List.groupBy _.Set do
          let sorted = group |> List.sortBy score
          sheet "best" sorted.Head
          sheet "middle" sorted[sorted.Length / 2]
          sheet "worst" (List.last sorted) ]

Directory.CreateDirectory out |> ignore
File.WriteAllText(Path.Combine(out, "sheets.json"), JsonSerializer.Serialize drawn)
