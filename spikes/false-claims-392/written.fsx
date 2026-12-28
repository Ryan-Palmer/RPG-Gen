/// #392: the pages a run wrote itself. Many runs play a saved story on, and its older pages lie in their pages.jsonl too.
/// A page is the run's own when the story's calls.jsonl has a call for it; without that file, when no earlier run holds its text.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.Json

let private runs = "I:/Repos/RPGGen/evals/runs"

let private called (turn: Saved.Turn) =
    let story = turn.Story.Replace("/", "-s")
    let file = Path.Combine(runs, turn.Run, "stories", story, "calls.jsonl")
    if File.Exists file then
        File.ReadLines file
        |> Seq.filter (fun line -> line.Trim() <> "")
        |> Seq.choose (fun line ->
            use parsed = JsonDocument.Parse line
            match parsed.RootElement.TryGetProperty "Number" with
            | true, number -> Some(number.GetInt32())
            | _ -> None)
        |> Set.ofSeq
        |> Some
    else
        None

/// The different turn pages that runs since `first` wrote, and how many stories had no calls.jsonl.
let pages (first: string) =
    let all = Saved.stories runs |> List.ofSeq |> List.collect Saved.turns
    let recent = all |> List.filter (fun turn -> String.CompareOrdinal(turn.Run, first) >= 0)
    let calls = recent |> List.groupBy (fun turn -> turn.Run, turn.Story) |> List.map (fun (key, turns) -> key, called turns.Head) |> Map.ofList
    let earliest = all |> List.groupBy _.Page.Narration |> List.map (fun (text, turns) -> text, (turns |> List.map _.Run |> List.min)) |> Map.ofList
    let own =
        recent
        |> List.filter (fun turn ->
            earliest[turn.Page.Narration] = turn.Run
            && (match calls[(turn.Run, turn.Story)] with
                | Some numbers -> numbers.Contains turn.Page.Number
                | None -> true))
        |> List.distinctBy _.Page.Narration
    printfn "since %s: %d pages held, %d different, %d written by their run (stories without calls.jsonl: %d of %d)" first recent.Length (recent |> List.distinctBy _.Page.Narration |> List.length) own.Length (calls |> Map.filter (fun _ found -> found.IsNone) |> Map.count) calls.Count
    own
