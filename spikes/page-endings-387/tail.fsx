// The Narrator's half of #387 alone: the page ends where the beat ends, and the Resolver's request is today's.
// So the 72 saved beats are told as they stand, twice by each: head, head2, tail, tail2.
//   dotnet fsi spikes/page-endings-387/tail.fsx dry
//   dotnet fsi spikes/page-endings-387/tail.fsx play <label>
//   dotnet fsi spikes/page-endings-387/tail.fsx make <run folder>       (readers/endings.md for reader-tail.md; readers/key.json stays unread)
//   dotnet fsi spikes/page-endings-387/tail.fsx score <run folder>      (T1 to T4 of docs/design/page-endings.md section 8)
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

let atBeat =
    swap
        ending
        "End where the beat ends: the last sentence tells the last thing the beat tells, in your own words and in the past tense. Add no weather, sound, silence or waiting after it, and do not ask a question."

/// Head and tail by turns, so every call follows one of the other's: neither gains from a prompt still in the cache.
let order = [ "head"; "tail"; "head2"; "tail2" ]

let armOf (name: string) = if name.StartsWith "head" then head else { head with Prompt = atBeat }

type Row =
    { Story: string
      Number: int
      Input: string
      Beat: string
      Seconds: float
      Text: string }

type Answer = { Id: int; Page: string; Present: bool }
type Read = { Arm: string; Story: string; Number: int }

let sentences (text: string) =
    Regex.Split(text.Trim(), @"(?<=[.!?]['""\u201d]?)\s+") |> List.ofArray

let last text = sentences text |> List.last

let plain (text: string) =
    Regex.Replace(Regex.Replace(text.ToLowerInvariant(), "[^a-z ]", ""), " +", " ").Trim()

let copied (row: Row) = plain (last row.Text) = plain (last row.Beat)

let rowsOf (run: string) (arm: string) =
    Jsonl.read<Row> (Path.Combine(run, arm + ".jsonl")) |> orFail

let play (label: string) =
    let out = Path.Combine(runs, DateTime.Now.ToString "yyyyMMdd-HHmmss" + "-" + label) |> Directory.CreateDirectory
    let mode = (ModelGuard.detect "before the probe").Result
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let client = Llm.chatClient http Llm.defaults
    let clock = Diagnostics.Stopwatch.StartNew()

    [ for index, turn in List.indexed (pagesOf "tune") do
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
                      Seconds = telling.Elapsed.TotalSeconds
                      Text = text }

                File.AppendAllText(Path.Combine(out.FullName, arm + ".jsonl"), Json.serialize row + "\n")
        })
    |> _.Wait()

    printfn $"{clock.Elapsed.TotalMinutes:F1} minutes; {out.FullName}"
    (ModelGuard.ensure (ModelGuard.live mode) "after the probe (its result is not valid)").Wait()

let make (run: string) =
    let folder = (Directory.CreateDirectory(Path.Combine(run, "readers"))).FullName

    let rows =
        [ for arm in order do
              for row in rowsOf run arm -> arm, row ]
        |> List.randomShuffleWith (Random 387)

    let items =
        rows
        |> List.mapi (fun index (_, row) ->
            let all = sentences row.Text
            let two = all |> List.skip (max 0 (all.Length - 2)) |> String.concat " "
            $"[{index + 1}] PLAYER: {row.Input}\nWHAT HAPPENED: {row.Beat}\nTHE PAGE ENDS: {two}")

    File.WriteAllText(Path.Combine(folder, "endings.md"), String.concat "\n\n" items)

    let key = rows |> List.map (fun (arm, row) -> { Arm = arm; Story = row.Story; Number = row.Number })
    File.WriteAllText(Path.Combine(folder, "key.json"), Json.serialize key)
    printfn $"{rows.Length} endings"

let score (run: string) =
    let folder = Path.Combine(run, "readers")
    let key = File.ReadAllText(Path.Combine(folder, "key.json")) |> Json.deserialize<Read list> |> orFail
    let readers = Directory.GetFiles(folder, "tail-*.jsonl") |> List.ofArray |> List.sort

    /// For each arm, its share of hits in points: the mean of the readers.
    let read (name: string) (hits: Answer -> bool) =
        let shares =
            readers
            |> List.map (fun file ->
                let answers = Jsonl.read<Answer> file |> orFail

                if (answers |> List.map _.Id) <> [ 1 .. key.Length ] then
                    failwith $"{file}: not one answer for each item, in order"

                List.zip key answers
                |> List.groupBy (fst >> _.Arm)
                |> List.map (fun (arm, own) ->
                    arm, 100.0 * float (own |> List.filter (snd >> hits) |> List.length) / float own.Length)
                |> Map.ofList)

        shares
        |> List.iteri (fun index share ->
            let arms = order |> List.map (fun arm -> $"{arm} {share[arm]:F0}%%") |> String.concat ", "
            printfn $"  {name}, reader {index + 1}: {arms}")

        order |> List.map (fun arm -> arm, shares |> List.averageBy (fun share -> share[arm])) |> Map.ofList

    let verdict (name: string) (passes: bool) (told: string) =
        printfn "%s: %s. %s" name (if passes then "PASSES" else "FAILS") told

    let both (first: string) (second: string) (shares: Map<string, float>) = (shares[first] + shares[second]) / 2.0
    let gap (shares: Map<string, float>) = abs (shares["head"] - shares["head2"])

    let empty = read "empty" (fun answer -> answer.Page = "sign" || answer.Page = "mood")
    let fall = both "head" "head2" empty - both "tail" "tail2" empty
    let needed = max 10.0 (2.0 * gap empty)
    verdict "T1 empty endings" (fall >= needed) $"The share falls by {fall:F1} points; needed {needed:F1}"

    let copies =
        order
        |> List.map (fun arm ->
            let rows = rowsOf run arm
            arm, 100.0 * float (rows |> List.filter copied |> List.length) / float rows.Length)
        |> Map.ofList

    let more = both "tail" "tail2" copies - both "head" "head2" copies
    let allowed = max 2.8 (gap copies)
    verdict "T2 copied last sentences" (more <= allowed) $"{Map.toList copies}: {more:F1} points more; allowed {allowed:F1}"

    let present = read "present tense" _.Present
    let morePresent = both "tail" "tail2" present - both "head" "head2" present
    verdict "T3 present tense" (morePresent <= 0.0) $"{morePresent:F1} points more; allowed 0"

    let seconds arm = rowsOf run arm |> List.map (fun row -> (row.Story, row.Number), row.Seconds) |> Map.ofList
    let times = order |> List.map (fun arm -> arm, seconds arm) |> Map.ofList

    let at (share: float) (values: float list) =
        let sorted = List.sort values
        sorted[int (share * float (sorted.Length - 1))]

    for arm in order do
        let own = times[arm].Values |> List.ofSeq
        printfn $"  {arm}: p50 {at 0.5 own:F2} s, p95 {at 0.95 own:F2} s"

    /// The middle difference, page by page.
    let paired (fresh: string) (old: string) =
        times[fresh]
        |> Map.toList
        |> List.choose (fun (page, value) -> times[old] |> Map.tryFind page |> Option.map (fun other -> value - other))
        |> at 0.5

    let slower = (paired "tail" "head" + paired "tail2" "head2") / 2.0
    let headGap = paired "head2" "head"
    verdict "T4 time" (slower <= 0.2) $"Paired p50 {slower:F2} s more; head again beside head {headGap:F2} s"

match List.ofArray fsi.CommandLineArgs |> List.tail with
| [ "dry" ] ->
    printfn "%d pages\n%s" (pagesOf "tune").Length (atBeat Prompts.narrator)
| [ "play"; label ] -> play label
| [ "make"; run ] -> make run
| [ "score"; run ] -> score run
| _ -> printfn "dry | play <label> | make <run> | score <run>"
