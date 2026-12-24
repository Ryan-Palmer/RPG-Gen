// Scores the readers' answers by the rules of sheet.md (#369): `dotnet fsi spikes/picture-reading/score.fsx <answers folder>`.
open System
open System.IO
open System.Text.Json

let folder = fsi.CommandLineArgs |> Array.last

type Line =
    { Pack: string
      Reader: int
      Picture: string
      Json: JsonElement }

let lines =
    Directory.GetFiles(folder, "*.jsonl")
    |> Array.sort
    |> Seq.collect (fun file -> File.ReadAllLines file |> Seq.filter (String.IsNullOrWhiteSpace >> not))
    |> Seq.map (fun text ->
        let json = JsonDocument.Parse(text).RootElement

        { Pack = json.GetProperty("pack").GetString()
          Reader = json.GetProperty("reader").GetInt32()
          Picture = json.GetProperty("picture").ToString()
          Json = json })
    |> List.ofSeq

let number (key: string) (line: Line) =
    match line.Json.TryGetProperty key with
    | true, value when value.ValueKind = JsonValueKind.Number -> Some(value.GetInt32())
    | _ -> None

let text (key: string) (line: Line) =
    match line.Json.TryGetProperty key with
    | true, value -> value.ToString()
    | _ -> ""

/// A picture whose mark was not written stops the count: a missing mark is not a 0.
let mark key line =
    match number key line with
    | Some value -> value
    | None -> failwith $"{line.Pack}-{line.Reader} {line.Picture} has no {key}"

let isPage (line: Line) = line.Picture |> Seq.forall Char.IsDigit

/// The two readers' lines of each picture.
let pairs (chosen: Line -> bool) =
    lines
    |> List.filter chosen
    |> List.groupBy (fun line -> line.Pack, line.Picture)
    |> List.choose (fun (key, both) ->
        match both |> List.sortBy _.Reader with
        | [ one; two ] -> Some(key, one, two)
        | other ->
            eprintfn "%A has %d lines" key other.Length
            None)

let faults =
    [ "missing"
      "extra"
      "likeness"
      "moment"
      "anatomy"
      "held"
      "state"
      "place"
      "light"
      "style"
      "text"
      "dull" ]

let harm mark = [| 0.0; 1.0; 3.0 |][mark]
let average values = if List.isEmpty values then nan else List.average values
let share test values = average (values |> List.map (fun value -> if test value then 1.0 else 0.0))

/// Cohen's kappa of two yes/no readings.
let kappa (readings: (bool * bool) list) =
    let agreed = readings |> share (fun (one, two) -> one = two)
    let first, second = readings |> share fst, readings |> share snd
    let chance = first * second + (1.0 - first) * (1.0 - second)
    if chance >= 1.0 then nan else (agreed - chance) / (1.0 - chance)

/// How much lower the other reader's `good` is where one reader marks the fault.
let dropOf fault both =
    let views =
        both
        |> List.collect (fun (_, one, two) -> [ mark fault one, mark "good" two; mark fault two, mark "good" one ])

    let goodOf test = views |> List.filter (fst >> test) |> List.map (snd >> float) |> average
    goodOf ((=) 0) - goodOf ((<) 0)

let table title keys both =
    printfn "\n## %s (%d pictures)\n" title (List.length both)
    printfn "| Fault | Any mark | Mark 2 | Both any | Both 2 | Score | Agree | Kappa | Kappa of 2 | Good drops by |"
    printfn "|---|---|---|---|---|---|---|---|---|---|"

    keys
    |> List.map (fun fault ->
        let marks = both |> List.map (fun (_, one, two) -> mark fault one, mark fault two)
        let each = marks |> List.collect (fun (one, two) -> [ one; two ])
        fault, marks, each, each |> List.map harm |> average)
    |> List.sortByDescending (fun (_, _, _, score) -> score)
    |> List.iter (fun (fault, marks, each, score) ->
        printfn
            "| %s | %.0f%% | %.0f%% | %.0f%% | %.0f%% | %.2f | %.0f%% | %.2f | %.2f | %.2f |"
            fault
            (100.0 * share ((<) 0) each)
            (100.0 * share ((=) 2) each)
            (100.0 * share (fun (one, two) -> one > 0 && two > 0) marks)
            (100.0 * share (fun (one, two) -> one = 2 && two = 2) marks)
            score
            (100.0 * share (fun (one, two) -> (one > 0) = (two > 0)) marks)
            (kappa (marks |> List.map (fun (one, two) -> one > 0, two > 0)))
            (kappa (marks |> List.map (fun (one, two) -> one = 2, two = 2)))
            (dropOf fault both))

    let good = both |> List.map (fun (_, one, two) -> mark "good" one, mark "good" two)

    printfn
        "\ngood: mean %.2f; mean difference %.2f; within one %.0f%%"
        (good |> List.collect (fun (one, two) -> [ float one; float two ]) |> average)
        (good |> List.map (fun (one, two) -> abs (float one - float two)) |> average)
        (100.0 * share (fun (one, two) -> abs (one - two) <= 1) good)

    printfn
        "good 1-2 from both: %.0f%%; 4-5 from both: %.0f%%"
        (100.0 * share (fun (one, two) -> one <= 2 && two <= 2) good)
        (100.0 * share (fun (one, two) -> one >= 4 && two >= 4) good)

let engraved = set [ "a"; "b"; "c"; "d"; "e"; "f"; "g"; "h"; "i"; "j" ]
let current = set [ "a"; "b"; "c"; "d"; "e"; "f" ]
let pages = pairs isPage
table "All page pictures" faults pages
table "Drawn 22-23 Dec, engraving" faults (pages |> List.filter (fun ((pack, _), _, _) -> current.Contains pack))
table "Other styles" faults (pages |> List.filter (fun ((pack, _), _, _) -> not (engraved.Contains pack)))

table
    "Portraits and covers"
    [ "likeness"; "anatomy"; "held"; "style"; "text"; "extra"; "dull" ]
    (pairs (fun line -> line.Picture.StartsWith "portrait" || line.Picture = "cover"))

let counts title key chosen =
    printfn "\n%s" title

    chosen
    |> List.countBy (text key)
    |> List.sortByDescending snd
    |> List.iter (fun (value, count) ->
        printfn "- %s: %d (%.0f%%)" value count (100.0 * float count / float chosen.Length))

let pageLines = lines |> List.filter isPage
counts "Worst fault" "worst" pageLines
counts "Seat of the worst fault" "seat" pageLines
counts "Framing" "framing" pageLines
counts "Line-up" "lineup" pageLines
counts "Faces" "faces" pageLines

printfn "\nSeat by worst fault (shot / drawing / silent)"

pageLines
|> List.groupBy (text "worst")
|> List.sortByDescending (snd >> List.length)
|> List.iter (fun (worst, of') ->
    let seats seat = of' |> List.filter (fun line -> text "seat" line = seat) |> List.length
    printfn "- %s: %d / %d / %d" worst (seats "shot") (seats "drawing") (seats "silent"))

printfn "\n## The same page drawn twice (g with i, h with j)"
let byPicture = pages |> List.map (fun (key, one, two) -> key, (one, two)) |> Map.ofList

let twins =
    [ "g", "i"; "h", "j" ]
    |> List.collect (fun (first, second) ->
        [ 0..12 ]
        |> List.choose (fun page ->
            Option.map2
                (fun one two -> one, two)
                (byPicture.TryFind(first, string page))
                (byPicture.TryFind(second, string page))))

for fault in faults do
    let serious (one, two) = harm (mark fault one) + harm (mark fault two) >= 3.0
    let first, second = twins |> List.map (fst >> serious), twins |> List.map (snd >> serious)
    let count test = List.zip first second |> List.filter test |> List.length

    printfn
        "- %s: in both drawings %d, in one %d, in none %d"
        fault
        (count (fun (one, two) -> one && two))
        (count (fun (one, two) -> one <> two))
        (count (fun (one, two) -> not one && not two))

printfn "\n## Pages by mean good"

pages
|> List.map (fun ((pack, picture), one, two) ->
    let harms = faults |> List.sumBy (fun fault -> harm (mark fault one) + harm (mark fault two))
    float (mark "good" one + mark "good" two) / 2.0, -harms / 2.0, pack, picture, text "worst" one, text "worst" two)
|> List.sort
|> List.iter (fun (good, harms, pack, picture, one, two) ->
    printfn "%.1f %5.1f %s/%s %s/%s" good -harms pack picture one two)
