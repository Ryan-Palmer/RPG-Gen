// Every figure of docs/design/beat-noise.md, from the saved rows (gather.fsx) and the readers' answers beside this file. No model.
//   dotnet fsi spikes/beat-noise-472/tallies.fsx <rows.jsonl>
// readers/keys.json names the 300 pages in the readers' order, so a later run in the folder cannot change the draw.
#load "../same-images-381/common.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Engine
open RPGGen.Eval
open Common

type Row =
    { Story: string
      Scenario: string
      Number: int
      Rolled: string
      News: int
      Beat: string
      Note: string
      State: string
      LastBeat: string }

type Key = { Story: string; Number: int }
type Kind = { Id: int; Beat: string }
type Tie = { Id: int; From: string; Use: bool; Met: string }
type Cut = { Id: int; End: string; Told: bool; Needs: string }

let readers = Path.Combine(__SOURCE_DIRECTORY__, "readers")
let answers<'answer> (name: string) = Jsonl.read<'answer> (Path.Combine(readers, name)) |> orFail

let all =
    Jsonl.read<Row> fsi.CommandLineArgs[1]
    |> orFail
    |> List.filter (fun row -> not (row.Story.Contains "-395") && not (row.Story.Contains "soak32"))

let distinct = all |> List.distinctBy (fun (row: Row) -> row.Beat)

let sentences (text: string) =
    Regex.Split(text.Trim(), @"(?<=[.!?]['""\u201d]?)\s+") |> List.ofArray

let noise =
    Regex(
        @"\b(thud|thump|thrum|hum\b|humm|scrap(?:e|es|ing)\b|grind|drag|splash|echo|rhythm|puls|vibrat|drumm|heartbeat|rattl|clink|chim|creak|groan|growl|howl|whisper|footstep|footfall|knock|tremor|rumbl|shadow|shape|silhouette|unseen|smell|scent|stench|glow|flicker|ripple|sound|noise)",
        RegexOptions.IgnoreCase
    )

let noisy (text: string) = noise.IsMatch text
let endsNoisy (beat: string) = beat <> "" && noisy (List.last (sentences beat))
let lines (text: string) = text.Replace("\r", "").Split '\n' |> List.ofArray
let linesOf (start: string) (row: Row) = lines row.Note |> List.filter _.StartsWith(start) |> String.concat " "

let itemsUnder (start: string) (row: Row) =
    lines row.Note
    |> List.skipWhile (fun line -> not (line.StartsWith start))
    |> List.truncate 100
    |> function
        | [] -> []
        | _ :: rest -> rest |> List.takeWhile _.StartsWith("- ")

let clues = itemsUnder "CLUES"
let scene = linesOf "SCENE QUESTION"
let question (row: Row) = (scene row).Split(" It can end:")[0]
let endings (row: Row) = (scene row).Split " It can end:" |> Array.tryItem 1 |> Option.defaultValue ""
let noisyClue (row: Row) = clues row |> List.exists noisy

let block (heading: string) (row: Row) =
    lines row.State |> List.skipWhile (fun line -> not (line.StartsWith heading)) |> List.takeWhile ((<>) "") |> String.concat "\n"

let percent part whole = if whole = 0 then 0.0 else 100.0 * float part / float whole
let share test items = percent (items |> List.filter test |> List.length) (List.length items)

// ---------- the 300 ----------

let keys = File.ReadAllText(Path.Combine(readers, "keys.json")) |> Json.deserialize<Key list> |> orFail
let byPage = all |> List.map (fun row -> (row.Story, row.Number), row) |> Map.ofList
let chosen = keys |> List.map (fun key -> byPage[(key.Story, key.Number)])
let kindsA, kindsB = answers<Kind> "beats-a.jsonl", answers<Kind> "beats-b.jsonl"
let read = List.zip3 chosen kindsA kindsB
let both (kinds: string list) (_, first: Kind, second: Kind) = List.contains first.Beat kinds && List.contains second.Beat kinds
let sign, empty = both [ "sign" ], both [ "sign"; "mood" ]

printfn $"{all.Length} rows, {distinct.Length} beats, {all |> List.distinctBy _.Story |> List.length} stories"
printfn "kinds a %A" (kindsA |> List.countBy _.Beat)
printfn "kinds b %A" (kindsB |> List.countBy _.Beat)
printfn $"agree {read |> List.filter (fun (_, first, second) -> first.Beat = second.Beat) |> List.length}; empty by both {read |> List.filter empty |> List.length}"
printfn $"three sentences: {chosen |> List.filter (fun row -> (sentences row.Beat).Length = 3) |> List.length}"

let hits = read |> List.filter (fun (row, _, _) -> endsNoisy row.Beat)
printfn $"word rule: {hits.Length} hits, {hits |> List.filter sign |> List.length} of {read |> List.filter sign |> List.length} signs"

for name, test in
    [ "no roll", fun row -> row.Rolled = "none"
      "won", fun row -> row.Rolled = "success"
      "mixed", fun row -> row.Rolled = "mixed"
      "failed", fun row -> row.Rolled = "failure"
      "pages 1 to 6", fun row -> row.Number < 7
      "pages 7 on", fun row -> row.Number >= 7
      "last beat quiet", fun row -> not (endsNoisy row.LastBeat)
      "last beat noisy", fun row -> endsNoisy row.LastBeat
      "scene and clue quiet", fun row -> not (noisy (scene row)) && not (noisyClue row)
      "scene and clue noisy", fun row -> noisy (scene row) && noisyClue row
      "no clue on offer", fun row -> (clues row).IsEmpty
      "a quiet clue", fun row -> not (clues row).IsEmpty && not (noisyClue row)
      "a noisy clue", noisyClue
      "scene has run 6 or more", fun row -> row.Note.Contains "This scene has run"
      "scene younger", fun row -> not (row.Note.Contains "This scene has run") ] do
    let group = read |> List.filter (fun (row, _, _) -> test row)
    printfn $"  {name, -26} {group.Length, 4}  sign {share sign group:F0}%%  empty {share empty group:F0}%%"

// ---------- what the signs are tied to ----------

let ties = List.zip (answers<Tie> "ties-c.jsonl") (answers<Tie> "ties-d.jsonl")

for name, value in [ "from", _.From; "use", _.Use >> string; "met", _.Met ] do
    let agree = ties |> List.filter (fun (first, second) -> value first = value second) |> List.length
    printfn "%s c %A d %A agree %d of %d" name (ties |> List.countBy (fst >> value)) (ties |> List.countBy (snd >> value)) agree ties.Length

/// Kinds of noise, each by its words: a sign is followed back by the first kind that its sentence has.
let families =
    [ @"thud|thump|footfall|footstep|step of|tread"
      @"thrum|hum\b|humm|vibrat|tremor|rumbl|puls|rhythm|heartbeat"
      @"scrap(?:e|es|ing)|grind|drag|slither"
      @"splash|ripple"
      @"clink|clang|clatter|rattl|chim|metallic"
      @"creak|groan"
      @"growl|howl|breath(?:ing)"
      @"whisper|voice|shout|cry|scream"
      @"knock"
      @"shadow|shape|silhouette|figure"
      @"smell|scent|stench"
      @"glow|flicker|light\b|lumin"
      @"fog|mist|smoke|spore"
      @"eyes"
      @"silence|stillness" ]
    |> List.map (fun words -> Regex($@"\b(?:{words})", RegexOptions.IgnoreCase))

let byStory = all |> List.groupBy _.Story |> Map.ofList

let first (row: Row) =
    let last = List.last (sentences row.Beat)

    match families |> List.tryFind (fun family -> family.IsMatch last) with
    | None -> "not traced"
    | Some family ->
        let clueText (page: Row) = clues page |> String.concat "\n"

        [ for page in byStory[row.Story] |> List.filter (fun page -> page.Number <= row.Number) |> List.sortBy _.Number do
              "an earlier beat", page.LastBeat
              "the plan or a clue", page.Note
              "the state", block "HERE:" page + block "FACTS:" page + block "LORE:" page ]
        |> List.tryFind (fun (_, text) -> family.IsMatch text)
        |> Option.map fst
        |> Option.defaultValue "this beat"

printfn "first seen %A" (read |> List.filter sign |> List.countBy (fun (row, _, _) -> first row))

// ---------- the last sentence cut off ----------

let cuts = List.zip (answers<Cut> "cut-e.jsonl") (answers<Cut> "cut-f.jsonl")

for name, value in [ "end", _.End; "told", _.Told >> string; "needs", _.Needs ] do
    printfn "%s e %A f %A" name (cuts |> List.countBy (fst >> value)) (cuts |> List.countBy (snd >> value))

// ---------- the word rule over all beats ----------

let offered = distinct |> List.collect clues |> List.distinct
printfn $"{offered.Length} clues, {share noisy offered:F0}%% with a noise word"

printfn "sentences in a beat, and the share that ends on a noise word (one scenario at a time, weighed alike for each length):"

let lengths = distinct |> List.groupBy (fun row -> min 5 (sentences row.Beat).Length) |> List.sortBy fst
let scenarioOf = distinct |> List.groupBy _.Scenario
let ends (row: Row) = endsNoisy row.Beat

for length, group in lengths do
    // Head to head inside a scenario: this length against three sentences, weighed by the smaller group.
    let pairs =
        [ for _, rows in scenarioOf do
              let these = rows |> List.filter (fun row -> min 5 (sentences row.Beat).Length = length)
              let three = rows |> List.filter (fun row -> (sentences row.Beat).Length = 3)

              if these.Length >= 3 && three.Length >= 3 then
                  let weight = float these.Length
                  weight, share (ends) these - share (ends) three ]

    let gap = if pairs.IsEmpty then nan else (pairs |> List.sumBy (fun (weight, gap) -> weight * gap)) / List.sumBy fst pairs
    printfn $"  {length} sentences: {group.Length} beats, {share (ends) group:F0}%%, against three in the same scenario {gap:F1} points"

/// Least squares with every column centred within its scenario; errors by story.
let factors: (string * (Row -> bool)) list =
    [ "last beat ended on noise", fun row -> endsNoisy row.LastBeat
      "the question holds noise", question >> noisy
      "the endings hold noise", endings >> noisy
      "a clue on offer holds noise", noisyClue
      "a clue on offer (any)", clues >> List.isEmpty >> not
      "state here holds noise", block "HERE:" >> noisy
      "facts or lore hold noise", fun row -> noisy (block "FACTS:" row + block "LORE:" row)
      "MEANWHILE", fun row -> row.Note.Contains "\nMEANWHILE"
      "somebody else is here", fun row -> row.State.Contains "People and creatures here:"
      "a roll failed", fun row -> row.Rolled = "failure" || row.Rolled = "mixed"
      "page 7 or later", fun row -> row.Number >= 7 ]

let short = distinct |> List.filter (fun row -> (sentences row.Beat).Length <= 3)
let bit value = if value then 1.0 else 0.0

let centred =
    [ for _, rows in short |> List.groupBy _.Scenario do
          let values = rows |> List.map (fun row -> [| yield! factors |> List.map (fun (_, test) -> bit (test row)); bit (endsNoisy row.Beat) |])
          let means = Array.init (factors.Length + 1) (fun column -> values |> List.averageBy (Array.item column))
          for row, value in List.zip rows values -> row.Story, Array.map2 (-) value means ]

let size = factors.Length

let rec eliminate (column: int) (matrix: float[][]) =
    if column = size then
        matrix
    else
        let pivot = matrix[column] |> Array.map (fun value -> value / matrix[column][column])

        matrix
        |> Array.mapi (fun row values -> if row = column then pivot else Array.map2 (fun value p -> value - matrix[row][column] * p) values pivot)
        |> eliminate (column + 1)

let gram = Array.init size (fun row -> Array.init size (fun column -> centred |> List.sumBy (fun (_, value) -> value[row] * value[column])))

let inverse =
    gram
    |> Array.mapi (fun row values -> Array.append values (Array.init size (fun column -> bit (row = column))))
    |> eliminate 0
    |> Array.map (Array.skip size)

let dot (left: float[]) (right: float[]) = Array.fold2 (fun sum a b -> sum + a * b) 0.0 left right
let moment = Array.init size (fun column -> centred |> List.sumBy (fun (_, value) -> value[column] * value[size]))
let effects = inverse |> Array.map (dot moment)

let clusters =
    centred
    |> List.groupBy fst
    |> List.map (fun (_, rows) ->
        rows
        |> List.map (fun (_, value) ->
            let left = value[size] - dot effects value[.. size - 1]
            value[.. size - 1] |> Array.map (fun cell -> cell * left))
        |> List.reduce (Array.map2 (+)))

printfn $"{short.Length} beats of up to three sentences, {share (ends) short:F0}%% end on a noise word; effect in points, and twice its error:"

for index, (name, test) in List.indexed factors do
    let error = clusters |> List.sumBy (fun cluster -> dot inverse[index] cluster ** 2.0) |> sqrt
    printfn $"  {name, -30} on {share test short:F0}%% of pages  {100.0 * effects[index]:F1} (± {196.0 * error:F1})"
