// How pages end in recent saved runs (#387): dark words in the last sentence against the page's other sentences, by seed, and
// by how the beat ends; then endings to read. No model.
//   dotnet fsi spikes/page-endings-387/endings.fsx count <run>[,<run>...]
//   dotnet fsi spikes/page-endings-387/endings.fsx read <how many> <run>[,<run>...]
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let names = (List.last args).Split ',' |> List.ofArray

/// The words of `SamenessMetrics.DarkEndings`, frozen there.
let menace =
    Regex(
        @"\b(shadow|dark|silence|loom|wait|closer|approach|depths|gloom|void|unseen|lurk|hungry|fog|mist(?!ake|ook|er|ress|rust))",
        RegexOptions.IgnoreCase
    )

let sentences (text: string) =
    Regex.Split(text.Trim(), @"(?<=[.!?]['""\u201d]?)\s+") |> List.ofArray |> List.filter (fun line -> line <> "")

let dark (text: string) = menace.IsMatch text

type Seen =
    { Run: string
      Scenario: string
      Seed: int
      Page: Page }

let pages =
    [ for run in names do
          match StoryJudge.readStories (Path.Combine(runs, run)) with
          | Error error -> failwith $"{run}: {error}"
          | Ok stories ->
              for story in stories do
                  for page in story.Pages do
                      if page.Number > 0 && page.Round.IsNone && page.Narration.Trim() <> "" then
                          { Run = run
                            Scenario = story.Scenario
                            Seed = story.Seed
                            Page = page } ]

let share test list =
    if List.isEmpty list then "-"
    else
        let hits = list |> List.filter test |> List.length
        $"{100.0 * float hits / float list.Length:F0}%% of {list.Length}"

let last (text: string) = sentences text |> List.last
let others (text: string) = sentences text |> List.rev |> List.tail

match args with
| "count" :: _ ->
    for run, seen in pages |> List.groupBy _.Run do
        let words = seen |> List.map _.Page.Narration
        printfn $"{run}: last sentence {words |> List.map last |> share dark}; other sentences {words |> List.collect others |> share dark}"

    let withBeat = pages |> List.filter (fun seen -> seen.Page.Beat.Trim() <> "")
    let ends (seen: Seen) = dark (last seen.Page.Narration)
    let darkBeat, plainBeat = withBeat |> List.partition (fun seen -> dark (last seen.Page.Beat))
    printfn $"beat's last sentence dark: {share (fun seen -> dark (last seen.Page.Beat)) withBeat}; its other sentences: {withBeat |> List.collect (fun seen -> others seen.Page.Beat) |> share dark}"
    printfn $"page ends dark when the beat does: {share ends darkBeat}; when it does not: {share ends plainBeat}"

    let inRow =
        pages
        |> List.groupBy (fun seen -> seen.Run, seen.Scenario, seen.Seed)
        |> List.collect (fun (_, seen) -> seen |> List.sortBy _.Page.Number |> List.map ends |> List.windowed 3)

    printfn $"three in a row dark: {share (List.forall id) inRow}"
| "read" :: count :: _ ->
    let random = Random 387

    for index, seen in pages |> List.sortBy (fun _ -> random.Next()) |> List.truncate (int count) |> List.indexed do
        printfn $"\n[{index + 1}] {seen.Run} {seen.Scenario} p{seen.Page.Number} | {seen.Page.Input}\n  BEAT ends: {last seen.Page.Beat}\n  PAGE ends: {sentences seen.Page.Narration |> List.rev |> List.truncate 2 |> List.rev |> String.concat (string ' ')}"
| _ -> failwith "count <runs> | read <how many> <runs>"
