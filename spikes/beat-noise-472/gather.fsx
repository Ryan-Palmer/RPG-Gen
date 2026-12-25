// Every saved turn page since 22 December with what the Resolver read for it, rebuilt by today's code (#472). No model.
//   dotnet fsi spikes/beat-noise-472/gather.fsx <out.jsonl>
#load "../same-images-381/common.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common

let runs = "I:/Repos/RPGGen/evals/runs"

/// Runs of whole stories: not the ones that start in a fight or before a foe, and not one-page probes.
let left = Regex(@"-(286-b|400|398|297|99|427|smoke|275|254)-|smoke")

let sentences (text: string) =
    Regex.Split(text.Trim(), @"(?<=[.!?]['""\u201d]?)\s+") |> List.ofArray

let rolled (page: Page) =
    let results =
        page.Rolls
        |> List.choose (function
            | RollResult.Checked(_, _, _, _, ok) -> Some ok
            | RollResult.Contested(_, _, _, _, ok) -> Some ok
            | _ -> None)

    if results.IsEmpty then "none"
    elif List.forall id results then "success"
    elif List.exists id results then "mixed"
    else "failure"

let kinds (page: Page) =
    page.Actions
    |> List.map (fun action ->
        match action.Kind with
        | NoRoll _ -> "NoRoll"
        | Check _ -> "Check"
        | Contest _ -> "Contest"
        | TakeRest _ -> "Rest"
        | Impossible _ -> "Impossible"
        | Attack _ -> "Attack"
        | _ -> "Other")
    |> List.distinct

let gather (out: string) =
    File.Delete out

    for folder in Directory.GetDirectories runs |> Array.sort do
        let name = Path.GetFileName folder

        if name >= "20261222" && not (left.IsMatch name) && File.Exists(Path.Combine(folder, "pages.jsonl")) then
            match StoryJudge.readStories folder with
            | Error error -> printfn $"{name}: {error}"
            | Ok stories ->
                let rows =
                    [ for story in stories do
                          let source =
                              { Code = $"{name}/{story.Scenario}-s{story.Seed}"
                                Group = ""
                                Run = name
                                Scenario = story.Scenario
                                Seed = story.Seed
                                Pages = 0 }

                          for turn in turnsOf source story.Pages do
                              let page = turn.Page

                              if isTurn turn && page.Beat <> "" && turn.Before.Combat.IsNone && turn.Previous.Length >= 1 then
                                  let last = List.last turn.Previous
                                  let nothing = Denials.foundNothing turn.Before page.Rolls

                                  {| Story = source.Code
                                     Scenario = story.Scenario
                                     Number = turn.Number
                                     Input = page.Input
                                     Beat = page.Beat
                                     Kinds = kinds page
                                     Rolled = rolled page
                                     News = page.Events |> List.filter Pacing.substantive |> List.length
                                     Ops = page.Requested |> List.map (Json.serialize >> fun op -> op.Split('"')[1])
                                     Note = NotebookPrompts.notebookNote turn.Before turn.Previous false nothing
                                     State = Slice.resolversState turn.Before []
                                     Story' = Slice.storySoFar turn.Previous |> String.concat "\n"
                                     LastBeat = last.Beat
                                     LastSummary = last.Summary
                                     Narration = page.Narration |} ]

                File.AppendAllLines(out, rows |> List.map Json.serialize)
                printfn $"{name}: {stories.Length} stories, {rows.Length} pages"

match List.ofArray fsi.CommandLineArgs |> List.tail with
| [ out ] -> gather out
| _ -> printfn "gather.fsx <out.jsonl>"
