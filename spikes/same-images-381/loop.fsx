// Marks D5 and P3 of #393 in play: do the house words build up over a story, and do pages copy the page before? No model.
//   dotnet fsi spikes/same-images-381/loop.fsx <run folder> [<run folder> ...]
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "common.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval
open Common

/// The most words in a row that both texts have.
let longestRun (one: string) (two: string) =
    let words (text: string) = Regex.Matches(text.ToLowerInvariant(), @"[\p{L}']+") |> Seq.map _.Value |> Array.ofSeq
    let two = words two

    words one
    |> Array.fold
        (fun (before: int[], best) word ->
            let runs = Array.init two.Length (fun at -> if two[at] <> word then 0 elif at = 0 then 1 else before[at - 1] + 1)
            runs, max best (Array.fold max 0 runs))
        (Array.zeroCreate two.Length, 0)
    |> snd

for run in List.ofArray fsi.CommandLineArgs |> List.tail do
    let stories = StoryJudge.readStories run |> orFail

    let turns =
        stories
        |> List.map (fun story ->
            let source =
                { Code = $"{story.Scenario}-s{story.Seed}"; Group = ""; Run = run; Scenario = story.Scenario; Seed = story.Seed; Pages = 0 }

            source.Code, turnsOf source story.Pages |> List.filter (fun turn -> turn.Number > 0))

    let house =
        turns
        |> List.collect (snd >> List.map (fun turn -> turn.Before.Bible.Title, turn.Page))
        |> SamenessMetrics.sameness
        |> _.HouseWords
        |> List.map _.Word

    /// On what part of the pages a house word stands, the mean over the ten.
    let share (turns: Turn list) =
        let pages = turns |> List.map (fun turn -> SamenessMetrics.imageWords turn.Page.Narration |> Set.ofArray)
        100.0 * (house |> List.averageBy (fun word -> pages |> List.averageBy (fun words -> if words.Contains word then 1.0 else 0.0)))

    let rows =
        turns
        |> List.choose (fun (code, turns) ->
            match turns |> List.partition (fun turn -> turn.Number <= 8) with
            | [], _
            | _, [] -> None
            | early, late -> Some(code, share early, share late))

    printfn "%s\nhouse words: %s" (Path.GetFileName run) (String.concat ", " house)

    for code, early, late in rows do
        printfn $"  {code}: pages 1 to 8 {early:F1}, from 9 on {late:F1}"

    if not rows.IsEmpty then
        let early, late = rows |> List.averageBy (fun (_, early, _) -> early), rows |> List.averageBy (fun (_, _, late) -> late)
        printfn $"D5: {early:F1} to {late:F1}, {late - early:F1} points (at most 5)"

    let copies =
        turns
        |> List.collect (fun (code, turns) ->
            turns
            |> List.map (fun turn -> code, turn, longestRun (List.last turn.Previous).Narration turn.Page.Narration))

    let atLeast words = copies |> List.filter (fun (_, _, run) -> run >= words)
    let long = (atLeast 8).Length
    printfn $"P3: {long} of {copies.Length} pages have 8 words in a row from the page before ({percent long copies.Length}); most {copies |> List.map (fun (_, _, run) -> run) |> List.max}"

    let whole = atLeast 40
    printfn $"Copied almost whole (40 words in a row or more): {whole.Length} of {copies.Length}"

    for code, turn, run in whole do
        printfn $"  {code} page {turn.Number}, {run} words. The player: {turn.Page.Input} Before that: {(List.last turn.Previous).Input}"
