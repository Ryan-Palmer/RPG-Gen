// Runs only with the second design's code (Prompts.turnNarrator), taken out after the gate: check out efb60fad to use it.
// The gate of the turn page's line (#387): the 119 unread saved beats told by the build's own prompts, twice by each.
// Marks: docs/design/page-endings.md section 9. The pages are spent once.
//   dotnet fsi spikes/page-endings-387/gate.fsx dry [tune]
//   dotnet fsi spikes/page-endings-387/gate.fsx play <label>
//   dotnet fsi spikes/page-endings-387/gate.fsx make <run folder>      (readers/1 and readers/2, half of the pages each; keys stay unread)
//   dotnet fsi spikes/page-endings-387/gate.fsx score <run folder>
// Readers write tail-<name>.jsonl (reader-tail.md), pairs-<name>.jsonl and sets-<name>.jsonl (reader-gate.md) in their half's folder.
#load "../same-images-381/arms.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.RegularExpressions
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common
open Arms

/// Head and new by turns, so every call follows one of the other's: neither gains from a prompt still in the cache.
let order = [ "head"; "new"; "head2"; "new2" ]

let armOf (name: string) =
    if name.StartsWith "head" then head else { head with Prompt = fun _ -> Prompts.turnNarrator }

type Row =
    { Story: string
      Number: int
      Input: string
      Beat: string
      Facts: string list
      Seconds: float
      Text: string }

type Told = { Arm: string; Story: string; Number: int }
type Sides = { A: string; B: string; Story: string; Number: int }
type Alike = { A: string; B: string }

type Key =
    { Endings: Told list
      Pairs: Sides list
      Sets: Alike list }

type Ending = { Id: int; Page: string; Present: bool }
type Set = { Id: int; Alike: string } // A, B or none

type Pair =
    { Id: int
      Better: string // A, B or none
      LeftOutA: bool
      LeftOutB: bool
      AddedA: bool
      AddedB: bool
      PictureA: bool
      PictureB: bool
      PressA: bool
      PressB: bool }

/// What the readers of one page said of one side of its pair.
type Judged = { LeftOut: bool; Added: bool; Picture: bool; Press: bool }

let sentences (text: string) =
    Regex.Split(text.Trim(), @"(?<=[.!?]['""\u201d]?)\s+") |> List.ofArray

let last text = sentences text |> List.last

let plain (text: string) =
    Regex.Replace(Regex.Replace(text.ToLowerInvariant(), "[^a-z ]", ""), " +", " ").Trim()

let copied (row: Row) = plain (last row.Text) = plain (last row.Beat)

/// `SamenessMetrics.menace`, frozen with #358; reported only.
let menace =
    Regex(
        @"\b(shadow|dark|silence|loom|wait|closer|approach|depths|gloom|void|unseen|lurk|hungry|fog|mist(?!ake|ook|er|ress|rust))",
        RegexOptions.IgnoreCase
    )

let rowsOf (run: string) (arm: string) =
    Jsonl.read<Row> (Path.Combine(run, arm + ".jsonl")) |> orFail

let byPage (rows: Row list) =
    rows |> List.map (fun row -> (row.Story, row.Number), row) |> Map.ofList

let play (label: string) =
    let out = Path.Combine(runs, DateTime.Now.ToString "yyyyMMdd-HHmmss" + "-" + label) |> Directory.CreateDirectory
    let mode = (ModelGuard.detect "before the gate").Result
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let client = Llm.chatClient http Llm.defaults
    let clock = Diagnostics.Stopwatch.StartNew()

    [ for index, turn in List.indexed (pagesOf "gate") do
          let start = index % order.Length
          for arm in List.skip start order @ List.truncate start order -> arm, turn ]
    |> TaskSeq.ofList
    |> TaskSeq.iterAsync (fun (arm, turn) ->
        task {
            let telling = Diagnostics.Stopwatch.StartNew()

            match! tell client (armOf arm) turn with
            | None -> printfn $"{arm} {turn.Source.Code} {turn.Number}: not told"
            | Some text ->
                let row =
                    { Story = turn.Source.Code
                      Number = turn.Number
                      Input = turn.Page.Input
                      Beat = turn.Page.Beat
                      Facts = (narratorParts turn).Facts
                      Seconds = telling.Elapsed.TotalSeconds
                      Text = text }

                File.AppendAllText(Path.Combine(out.FullName, arm + ".jsonl"), Json.serialize row + "\n")
        })
    |> _.Wait()

    printfn $"{clock.Elapsed.TotalMinutes:F1} minutes; {out.FullName}"
    (ModelGuard.ensure (ModelGuard.live mode) "after the gate (its result is not valid)").Wait()

/// The pages that all four arms told.
let toldByAll (run: string) =
    let arms = order |> List.map (fun arm -> arm, rowsOf run arm |> byPage) |> Map.ofList
    let pages = arms["head"].Keys |> Seq.filter (fun page -> arms.Values |> Seq.forall _.ContainsKey(page)) |> List.ofSeq
    arms, pages

let make (run: string) =
    let arms, pages = toldByAll run
    let random = Random 3879
    let mixed = pages |> List.randomShuffleWith random

    /// `fresh` and `old` on sides drawn by lot.
    let sided (old: string) (fresh: string) = if random.Next 2 = 0 then old, fresh else fresh, old

    for half, own in List.indexed (List.splitInto 2 mixed) do
        let folder = (Directory.CreateDirectory(Path.Combine(run, "readers", string (half + 1)))).FullName

        let endings =
            [ for arm in order do
                  for page in own -> arm, arms[arm][page] ]
            |> List.randomShuffleWith random

        let pairs =
            [ for old, fresh in [ "head", "new"; "head2", "new2" ] do
                  for page in own -> sided old fresh, page ]
            |> List.randomShuffleWith random

        // Six pages of six stories in each set, the same six on both sides.
        let sets =
            [ for _ in 1..10 ->
                  sided "head" "new",
                  own |> List.groupBy fst |> List.randomSampleWith random 6 |> List.map (snd >> List.randomChoiceWith random) ]

        let write (name: string) (items: string list) =
            File.WriteAllText(Path.Combine(folder, name), String.concat "\n\n" items)

        endings
        |> List.mapi (fun index (_, row) ->
            let all = sentences row.Text
            let two = all |> List.skip (max 0 (all.Length - 2)) |> String.concat " "
            $"[{index + 1}] PLAYER: {row.Input}\nWHAT HAPPENED: {row.Beat}\nTHE PAGE ENDS: {two}")
        |> write "endings.md"

        pairs
        |> List.mapi (fun index ((a, b), page) ->
            let one, two = arms[a][page], arms[b][page]
            let facts = one.Facts |> List.map (fun fact -> $"- {fact}") |> String.concat "\n"
            $"## {index + 1}\nPLAYER: {one.Input}\nWHAT HAPPENED: {one.Beat}\n{facts}\nA: {one.Text}\nB: {two.Text}")
        |> write "pairs.md"

        let lastLines (arm: string) (chosen: (string * int) list) =
            chosen
            |> List.map (fun page ->
                let row: Row = arms[arm][page]
                "- " + last row.Text)
            |> String.concat "\n"

        sets
        |> List.mapi (fun index ((a, b), chosen) -> $"## {index + 1}\nA\n{lastLines a chosen}\nB\n{lastLines b chosen}")
        |> write "sets.md"

        let key =
            { Endings = endings |> List.map (fun (arm, row) -> { Arm = arm; Story = row.Story; Number = row.Number })
              Pairs = pairs |> List.map (fun ((a, b), (story, number)) -> { A = a; B = b; Story = story; Number = number })
              Sets = sets |> List.map (fun ((a, b), _) -> { A = a; B = b }) }

        File.WriteAllText(Path.Combine(folder, "key.json"), Json.serialize key)
        printfn $"half {half + 1}: {own.Length} pages, {endings.Length} endings, {pairs.Length} pairs, {sets.Length} pairs of sets"

/// The readers' answers of one kind in one half, each beside its key; every item once and in order.
let inline answers<'answer, 'key when 'answer: (member Id: int)> (folder: string) (name: string) (key: 'key list) =
    let files = Directory.GetFiles(folder, $"{name}-*.jsonl") |> List.ofArray |> List.sort

    if files.Length <> 2 then
        failwith $"{folder}: {files.Length} readers' files of {name}, not 2"

    files
    |> List.collect (fun file ->
        let own = Jsonl.read<'answer> file |> orFail

        if (own |> List.map _.Id) <> [ 1 .. key.Length ] then
            failwith $"{file}: not one answer for each item, in order"

        List.zip key own)

let score (run: string) =
    let arms, pages = toldByAll run
    let count = float pages.Length

    let halves =
        [ for half in [ "1"; "2" ] do
              let folder = Path.Combine(run, "readers", half)
              folder, File.ReadAllText(Path.Combine(folder, "key.json")) |> Json.deserialize<Key> |> orFail ]

    /// Each arm's share of hits on each page: 0, a half or 1, the mean of its two readers.
    let shares (hits: (string * (string * int) * bool) list) =
        hits
        |> List.groupBy (fun (arm, _, _) -> arm)
        |> List.map (fun (arm, own) ->
            arm,
            own
            |> List.groupBy (fun (_, page, _) -> page)
            |> List.map (fun (page, own) -> page, own |> List.averageBy (fun (_, _, hit) -> if hit then 1.0 else 0.0))
            |> Map.ofList)
        |> Map.ofList

    /// An arm's points of 100 over all its pages.
    let points (shares: Map<string, Map<string * int, float>>) (arm: string) = 100.0 * Seq.average shares[arm].Values
    let both (value: string -> float) (one: string) (two: string) = (value one + value two) / 2.0

    let tell (name: string) (value: string -> float) =
        let each = order |> List.map (fun arm -> $"{arm} {value arm:F1}") |> String.concat ", "
        printfn $"  {name}: {each}"

    let verdict (name: string) (passes: bool) (told: string) =
        printfn "%s: %s. %s" name (if passes then "PASSES" else "FAILS") told

    /// How far head's two runs lie apart by luck, in points: their gap, or twice the standard error of the mean of two runs
    /// beside the mean of two others, from how often head's runs disagree on the same page.
    let spread (shares: Map<string, Map<string * int, float>>) =
        let gap = abs (points shares "head" - points shares "head2")
        let unlike = pages |> List.averageBy (fun page -> pown (shares["head"][page] - shares["head2"][page]) 2)
        max gap (200.0 * sqrt (unlike / 2.0 / count))

    /// Above this many points of noise the readers' question cannot show harm: the mark is not measured, and does not pass.
    let cap = 8.0

    /// `sign`: 1 when more is worse, -1 when less is.
    let noWorse (name: string) (sign: float) (shares: Map<string, Map<string * int, float>>) =
        tell name (points shares)
        let worse = sign * (both (points shares) "new" "new2" - both (points shares) "head" "head2")
        let limit = spread shares
        let told = $"{worse:F1} points worse; limit {limit:F1}"

        if limit > cap then
            printfn "%s: NOT MEASURED (does not pass). %s, over the cap of %.0f" name told cap
        else
            verdict name (worse <= limit) told

    let endings =
        halves
        |> List.collect (fun (folder, key) -> answers<Ending, Told> folder "tail" key.Endings)
        |> List.map (fun (told, answer) -> told.Arm, (told.Story, told.Number), answer)

    let empty = endings |> List.map (fun (arm, page, answer) -> arm, page, answer.Page = "sign" || answer.Page = "mood") |> shares
    let gap = abs (points empty "head" - points empty "head2")
    let fall = both (points empty) "head" "head2" - both (points empty) "new" "new2"
    let needed = max 10.0 (2.0 * gap)
    tell "empty" (points empty)
    verdict "T1 empty endings" (fall >= needed) $"The share falls by {fall:F1} points; needed {needed:F1}"

    let rowShare (test: Row -> bool) (arm: string) =
        100.0 * float (pages |> List.filter (fun page -> test (arms[arm][page])) |> List.length) / count

    let more = both (rowShare copied) "new" "new2" - both (rowShare copied) "head" "head2"
    let allowed = max 2.8 (abs (rowShare copied "head" - rowShare copied "head2"))
    tell "copied" (rowShare copied)
    verdict "T2 copied last sentences" (more <= allowed) $"{more:F1} points more; allowed {allowed:F1}"

    let present = endings |> List.map (fun (arm, page, answer) -> arm, page, answer.Present) |> shares
    let morePresent = both (points present) "new" "new2" - both (points present) "head" "head2"
    tell "present tense" (points present)
    verdict "T3 present tense" (morePresent <= 0.0) $"{morePresent:F1} points more; allowed 0"

    let at (share: float) (values: float list) =
        let sorted = List.sort values
        sorted[int (share * float (sorted.Length - 1))]

    let seconds (arm: string) (page: string * int) =
        let row: Row = arms[arm][page]
        row.Seconds

    for arm in order do
        let own = pages |> List.map (seconds arm)
        printfn $"  {arm}: p50 {at 0.5 own:F2} s, p95 {at 0.95 own:F2} s"

    /// The middle difference, page by page.
    let paired (fresh: string) (old: string) =
        pages |> List.map (fun page -> seconds fresh page - seconds old page) |> at 0.5

    let slower = (paired "new" "head" + paired "new2" "head2") / 2.0
    let headGap = paired "head2" "head"
    verdict "T4 time" (slower <= 0.2) $"Paired p50 {slower:F2} s more; head again beside head {headGap:F2} s"

    let pairs = halves |> List.collect (fun (folder, key) -> answers<Pair, Sides> folder "pairs" key.Pairs)

    let judged (test: Judged -> bool) =
        pairs
        |> List.collect (fun (sides, answer) ->
            let page = sides.Story, sides.Number

            let a =
                { LeftOut = answer.LeftOutA; Added = answer.AddedA; Picture = answer.PictureA; Press = answer.PressA }

            let b =
                { LeftOut = answer.LeftOutB; Added = answer.AddedB; Picture = answer.PictureB; Press = answer.PressB }

            [ sides.A, page, test a; sides.B, page, test b ])
        |> shares

    noWorse "G1 presses the player" 1.0 (judged _.Press)
    noWorse "G2 leaves out" 1.0 (judged _.LeftOut)
    noWorse "G3 adds" 1.0 (judged _.Added)
    noWorse "G4 the place can be pictured" -1.0 (judged _.Picture)

    printfn "Reported only"

    /// How often a reader who chose named new.
    let named (choices: (string * string * string) list) =
        let chosen =
            choices
            |> List.choose (fun (a, b, choice) ->
                match choice with
                | "A" -> Some a
                | "B" -> Some b
                | _ -> None)

        let fresh = chosen |> List.filter _.StartsWith("new") |> List.length
        $"new {fresh}/{chosen.Length} {percent fresh chosen.Length}"

    let better = pairs |> List.map (fun (sides, answer) -> sides.A, sides.B, answer.Better) |> named

    let alike =
        halves
        |> List.collect (fun (folder, key) -> answers<Set, Alike> folder "sets" key.Sets)
        |> List.map (fun (sides, answer) -> sides.A, sides.B, answer.Alike)
        |> named

    printfn $"  better page: {better}; more alike set: {alike}"
    let words (arm: string) = 
        pages
        |> List.averageBy (fun page ->
            let row: Row = arms[arm][page]
            float (Text.words row.Text).Length)

    tell "words a page" words
    let mean = both words "new" "new2"
    printfn "  new's mean is %.0f words%s" mean (if mean < 110.0 then ": UNDER 110" else "")
    tell "dark last sentence" (rowShare (fun row -> menace.IsMatch(last row.Text)))

    for arm in order do
        let own = endings |> List.filter (fun (name, _, _) -> name = arm) |> List.countBy (fun (_, _, answer) -> answer.Page)
        let told = own |> List.sortByDescending snd |> List.map (fun (kind, hits) -> $"{kind} {hits}") |> String.concat ", "
        printfn $"  kinds, both readers, {arm}: {told}"

match List.ofArray fsi.CommandLineArgs |> List.tail with
| "dry" :: rest ->
    let set = rest |> List.tryHead |> Option.defaultValue "gate"
    let pages = pagesOf set
    printfn $"{pages.Length} pages, {pages |> List.map _.Source.Code |> List.distinct |> List.length} stories"
    printfn "%s" Prompts.turnNarrator
| [ "play"; label ] -> play label
| [ "make"; run ] -> make run
| [ "score"; run ] -> score run
| _ -> printfn "dry [set] | play <label> | make <run> | score <run>"
